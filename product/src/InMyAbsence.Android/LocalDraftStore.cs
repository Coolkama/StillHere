using System.Security.Cryptography;
using System.Text.Json;
using Android.Content;
using Android.Security.Keystore;
using InMyAbsence.Core;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;

namespace InMyAbsence.AndroidApp;

// Independent local-only encrypted store. The backend connection key is never reused here.
public static class LocalDraftStore
{
    const string Alias="ima_local_drafts_wrap_v1";
    const string Record="ciphertext_v1";
    const int MaxPackedBytes=WorkspaceCrypto.MaxBytes;
    static readonly object Gate=new();
    public sealed class Envelope
    {
        public int Version {get;set;}
        public List<LocalDraft> Drafts {get;set;}=[];
        public ReleasePreferences? Preferences {get;set;}
    }
    static ISharedPreferences Prefs(Context c)=>c.GetSharedPreferences("ima_local_drafts",FileCreationMode.Private)!;
    static KeyStore Store()
    {
        var k=KeyStore.GetInstance("AndroidKeyStore")!;k.Load(null);return k;
    }
    // Explicit destructive choice on the terminal screen, separate from closing service.
    public static void RemoveAll(Context c)
    {
        lock(Gate)
        {
            using var ks=Store();if(ks.ContainsAlias(Alias))ks.DeleteEntry(Alias);
            using var e=Prefs(c).Edit()!;
            if(!e.Clear()!.Commit())throw new ProbeFailure("DRAFT_CLEAR_FAILED");
        }
    }
    public static List<LocalDraft> Read(Context c)
    {
        lock(Gate)return ReadCore(c).Drafts;
    }
    public static ReleasePreferences Preferences(Context c)
    {
        lock(Gate)return ReadCore(c).Preferences??ReleasePreferences.Default;
    }
    public static List<LocalDraft> SavePreferences(Context c,ReleasePreferences preferences)
    {
        lock(Gate)
        {
            var old=ReadCore(c);
            var records=ReleasePreparation.ChangePreferences(old.Drafts,old.Preferences??ReleasePreferences.Default,preferences);
            WriteCore(c,records,preferences);
            return ReadCore(c).Drafts;
        }
    }
    public static byte[] ExportWorkspace(Context c)
    {
        lock(Gate)
        {
            var envelope=ReadCore(c);
            envelope.Preferences??=ReleasePreferences.Default;
            return JsonSerializer.SerializeToUtf8Bytes(envelope);
        }
    }
    static Envelope ReadCore(Context c)
    {
        using var ks=Store();
        var prefs=Prefs(c);
        var packedText=prefs.GetString(Record,null);
        if(packedText is null)
        {
            if(ks.ContainsAlias(Alias))throw new ProbeFailure("LOCAL_DRAFT_RECORD_MISSING");
            return new Envelope{Version=1};
        }
        if(!ks.ContainsAlias(Alias)||packedText.Length>MaxPackedBytes*2)
            throw new ProbeFailure("LOCAL_DRAFT_STORAGE_INVALID");
        byte[] packed=Convert.FromBase64String(packedText);
        if(packed.Length<28||packed.Length>MaxPackedBytes)throw new ProbeFailure("LOCAL_DRAFT_STORAGE_INVALID");
        using var cipher=Cipher.GetInstance("AES/GCM/NoPadding")!;
        using var key=ks.GetKey(Alias,null)!;
        using var spec=new GCMParameterSpec(128,packed[..12]);
        cipher.Init(Javax.Crypto.CipherMode.DecryptMode,key,spec);
        byte[] plain=cipher.DoFinal(packed[12..])!;
        try
        {
            var envelope=JsonSerializer.Deserialize<Envelope>(plain)??throw new ProbeFailure("LOCAL_DRAFT_STORAGE_INVALID");
            if(envelope.Version!=1)throw new ProbeFailure("LOCAL_DRAFT_STORAGE_VERSION");
            DraftRules.ValidateStore(envelope.Drafts);
            var preferences=envelope.Preferences??ReleasePreferences.Default;
            preferences.Validate();
            foreach(var d in envelope.Drafts.Where(d=>d.Reviewed))
                ReleasePreparation.ValidateReady(d.Content,preferences);
            return envelope;
        }
        finally{CryptographicOperations.ZeroMemory(plain);}
    }
    static void WriteCore(Context c,List<LocalDraft> records,ReleasePreferences preferences)
    {
        DraftRules.ValidateStore(records);preferences.Validate();
        byte[] plain=JsonSerializer.SerializeToUtf8Bytes(new Envelope{Version=1,Drafts=records,Preferences=preferences});
        try
        {
            if(plain.Length>MaxPackedBytes-28)throw new InvalidOperationException("The local preview storage limit has been reached.");
            using var ks=Store();
            if(!ks.ContainsAlias(Alias))
            {
                using var gen=KeyGenerator.GetInstance("AES","AndroidKeyStore")!;
                using var builder=new KeyGenParameterSpec.Builder(Alias,KeyStorePurpose.Encrypt|KeyStorePurpose.Decrypt);
                builder.SetKeySize(256);builder.SetBlockModes("GCM");builder.SetEncryptionPaddings("NoPadding");
                using var parameters=builder.Build();gen.Init(parameters);
                using var generated=gen.GenerateKey()!;
            }
            using var encryptionStore=Store();
            using var key=encryptionStore.GetKey(Alias,null)!;
            using var cipher=Cipher.GetInstance("AES/GCM/NoPadding")!;
            cipher.Init(Javax.Crypto.CipherMode.EncryptMode,key);
            byte[] iv=cipher.GetIV()!,encrypted=cipher.DoFinal(plain)!;
            if(iv.Length!=12||encrypted.Length!=plain.Length+16)throw new ProbeFailure("LOCAL_DRAFT_ENCRYPTION_FAILED");
            using var edit=Prefs(c).Edit()!;
            if(!edit.PutString(Record,Convert.ToBase64String([..iv,..encrypted]))!.Commit())
                throw new ProbeFailure("LOCAL_DRAFT_SAVE_FAILED");
        }
        finally{CryptographicOperations.ZeroMemory(plain);}
    }
    public static List<LocalDraft> Save(Context c,Guid id,int revision,DraftContent content,bool reviewed=false,ReleasePreferences? expectedPreferences=null,bool groupConfirmed=false)
    {
        lock(Gate)
        {
            var old=ReadCore(c);var preferences=old.Preferences??ReleasePreferences.Default;
            if(reviewed&&preferences!=expectedPreferences)throw new InvalidOperationException("Your settings changed. Review the message again.");
            var records=DraftRules.Save(old.Drafts,id,revision,content,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),reviewed,preferences,groupConfirmed);
            WriteCore(c,records,preferences);
            return ReadCore(c).Drafts;
        }
    }
    public static List<LocalDraft> ConfirmReview(Context c,Guid id,int revision,ReleasePreferences expected)
    {
        lock(Gate)
        {
            var old=ReadCore(c);var preferences=old.Preferences??ReleasePreferences.Default;
            if(preferences!=expected)throw new InvalidOperationException("Your settings changed. Review again.");
            var records=DraftRules.ConfirmReview(old.Drafts,id,revision,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),preferences);
            WriteCore(c,records,preferences);return ReadCore(c).Drafts;
        }
    }
    public static List<LocalDraft> Delete(Context c,Guid id,int revision)
    {
        lock(Gate)
        {
            var old=ReadCore(c);
            var records=DraftRules.Delete(old.Drafts,id,revision);
            WriteCore(c,records,old.Preferences??ReleasePreferences.Default);
            return ReadCore(c).Drafts;
        }
    }
}


