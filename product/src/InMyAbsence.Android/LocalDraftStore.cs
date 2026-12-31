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
    const int MaxPackedBytes=2_000_000;
    static readonly object Gate=new();
    public sealed class Envelope
    {
        public int Version {get;set;}
        public List<LocalDraft> Drafts {get;set;}=[];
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
        lock(Gate)return ReadCore(c);
    }
    static List<LocalDraft> ReadCore(Context c)
    {
        using var ks=Store();
        var prefs=Prefs(c);
        var packedText=prefs.GetString(Record,null);
        if(packedText is null)
        {
            if(ks.ContainsAlias(Alias))throw new ProbeFailure("LOCAL_DRAFT_RECORD_MISSING");
            return [];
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
            return envelope.Drafts;
        }
        finally{CryptographicOperations.ZeroMemory(plain);}
    }
    static void WriteCore(Context c,List<LocalDraft> records)
    {
        DraftRules.ValidateStore(records);
        byte[] plain=JsonSerializer.SerializeToUtf8Bytes(new Envelope{Version=1,Drafts=records});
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
    public static List<LocalDraft> Save(Context c,Guid id,int revision,DraftContent content)
    {
        lock(Gate)
        {
            var records=DraftRules.Save(ReadCore(c),id,revision,content,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            WriteCore(c,records);
            return ReadCore(c);
        }
    }
    public static List<LocalDraft> Delete(Context c,Guid id,int revision)
    {
        lock(Gate)
        {
            var records=DraftRules.Delete(ReadCore(c),id,revision);
            WriteCore(c,records);
            return ReadCore(c);
        }
    }
}
