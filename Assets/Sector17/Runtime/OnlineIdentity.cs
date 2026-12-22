using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Sector17
{
    // Windows DPAPI binds the installation secret to this Windows user. No game save,
    // Settings UI, logs, network URL, installer, ZIP or friend profile contains the secret.
    internal static class OnlineIdentity
    {
        static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sector17","Online");
        static string PathName=>Path.Combine(Root,"identity-v1.dat");
        internal static bool Exists=>File.Exists(PathName);
        [StructLayout(LayoutKind.Sequential)]struct Blob{internal int Size;internal IntPtr Data;}
        [DllImport("crypt32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CryptProtectData(ref Blob input,string desc,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob output);
        [DllImport("crypt32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CryptUnprotectData(ref Blob input,IntPtr desc,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob output);
        [DllImport("kernel32.dll")]static extern IntPtr LocalFree(IntPtr p);
        static byte[] Protect(byte[] bytes,bool seal){
            var input=new Blob{Size=bytes.Length,Data=Marshal.AllocHGlobal(bytes.Length)};Blob output=default;
            try{Marshal.Copy(bytes,0,input.Data,bytes.Length);bool ok=seal?
                CryptProtectData(ref input,"Sector17 Online",IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output):
                CryptUnprotectData(ref input,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output);
                if(!ok||output.Size<1||output.Size>8192)throw new IOException("Недоступен ключ профиля Windows");
                byte[] result=new byte[output.Size];Marshal.Copy(output.Data,result,0,result.Length);return result;
            }finally{if(input.Data!=IntPtr.Zero)Marshal.FreeHGlobal(input.Data);if(output.Data!=IntPtr.Zero)LocalFree(output.Data);}
        }
        static string Text(byte[] b){if(b.Length!=32)throw new IOException();return Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');}
        internal static string RandomToken(){var b=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);try{return Text(b);}finally{Array.Clear(b,0,b.Length);}}
        internal static bool WindowsProtectionCheck(){
            byte[] raw=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(raw);
            try{var sealedBytes=Protect(raw,true);var result=Protect(sealedBytes,false);
                try{return Convert.ToBase64String(raw)==Convert.ToBase64String(result)&&!String.Equals(Convert.ToBase64String(raw),Convert.ToBase64String(sealedBytes),StringComparison.Ordinal);}
                finally{Array.Clear(result,0,result.Length);}
            }catch(Exception){return false;}finally{Array.Clear(raw,0,raw.Length);}
        }
        internal static string Read(bool create){
            if(File.Exists(PathName)){var fi=new FileInfo(PathName);if(fi.Length<1||fi.Length>8192)throw new IOException();
                var raw=Protect(File.ReadAllBytes(PathName),false);try{return Text(raw);}finally{Array.Clear(raw,0,raw.Length);}}
            if(!create)return "";
            Directory.CreateDirectory(Root);var key=new byte[32];using(var r=RandomNumberGenerator.Create())r.GetBytes(key);
            var temp=Path.Combine(Root,"new-"+Guid.NewGuid().ToString("N")+".tmp");
            try{File.WriteAllBytes(temp,Protect(key,true));try{File.Move(temp,PathName);}catch(IOException){if(File.Exists(PathName))return Read(false);throw;}
                return Text(key);
            }finally{Array.Clear(key,0,key.Length);if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
