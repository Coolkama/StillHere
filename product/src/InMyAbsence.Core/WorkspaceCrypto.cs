using System.Security.Cryptography;
using System.Text;

namespace InMyAbsence.Core;

public static class WorkspaceCrypto
{
    public const int MaxBytes=18_000_000;
    static readonly byte[] Aad=Encoding.UTF8.GetBytes("IMA workspace v1");
    static byte[] Derive(byte[] deviceKey,string label)
    {
        if(deviceKey.Length!=32)throw new ArgumentException("Invalid workspace key.");
        return HMACSHA256.HashData(deviceKey,Encoding.UTF8.GetBytes(label));
    }
    public static string Tag(byte[] key,byte[] plaintext)
    {
        var k=Derive(key,"IMA workspace content tag v1");
        try{return Convert.ToHexString(HMACSHA256.HashData(k,plaintext)).ToLowerInvariant();}
        finally{CryptographicOperations.ZeroMemory(k);}
    }
    public static byte[] Encrypt(byte[] key,byte[] plaintext)
    {
        if(plaintext.Length>MaxBytes-28)throw new ArgumentException("Workspace size limit exceeded.");
        var k=Derive(key,"IMA workspace encryption v1");
        try
        {
            using var aes=new AesGcm(k,16);
            var nonce=RandomNumberGenerator.GetBytes(12);var cipher=new byte[plaintext.Length];var tag=new byte[16];
            aes.Encrypt(nonce,plaintext,cipher,tag,Aad);
            return [..nonce,..tag,..cipher];
        }
        finally{CryptographicOperations.ZeroMemory(k);}
    }
    public static byte[] Decrypt(byte[] key,byte[] packed)
    {
        if(packed.Length<28||packed.Length>MaxBytes)throw new ArgumentException("Invalid workspace size.");
        var k=Derive(key,"IMA workspace encryption v1");
        byte[] plain=new byte[packed.Length-28];
        try
        {
            using var aes=new AesGcm(k,16);aes.Decrypt(packed.AsSpan(0,12),packed.AsSpan(28),packed.AsSpan(12,16),plain,Aad);return plain;
        }
        catch{CryptographicOperations.ZeroMemory(plain);throw;}
        finally{CryptographicOperations.ZeroMemory(k);}
    }
    public static string Digest(byte[] packed)=>Convert.ToHexString(SHA256.HashData(packed)).ToLowerInvariant();
}
