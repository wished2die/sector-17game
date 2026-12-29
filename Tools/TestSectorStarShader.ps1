# CPU-only HLSL compiler proof. Uses the real effect body; substitutes declarations
# for Unity's camera constants. Player import/render verification is separate.
param([string]$Project=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'
$source=Get-Content -Raw -LiteralPath (Join-Path $Project 'Assets/Resources/Sector17/SectorStarSky.shader')
$body=([regex]::Match($source,'(?s)HLSLPROGRAM(.*?)ENDHLSL')).Groups[1].Value
if(!$body){throw 'Missing HLSLPROGRAM'}
$body=[regex]::Replace($body,'(?m)^\s*#(?:pragma|include)[^\r\n]*','')
if(-not ('Sector17StarCompiler' -as [type])){
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class Sector17StarCompiler {
    [DllImport("d3dcompiler_47.dll",CallingConvention=CallingConvention.StdCall,CharSet=CharSet.Ansi)]
    static extern int D3DCompile(byte[] src,UIntPtr size,string file,IntPtr defines,IntPtr includes,string entry,string target,uint flags,uint flags2,out IntPtr blob,out IntPtr err);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr PtrFn(IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate UIntPtr SizeFn(IntPtr p);
    static T Method<T>(IntPtr p,int idx) where T:class {
        var ptr=Marshal.ReadIntPtr(Marshal.ReadIntPtr(p),idx*IntPtr.Size);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(ptr,typeof(T));
    }
    public static int Run(string src,string entry,string target){
        var bytes=Encoding.UTF8.GetBytes(src);IntPtr blob,err;
        int hr=D3DCompile(bytes,(UIntPtr)bytes.Length,"SectorStarSky.hlsl",IntPtr.Zero,IntPtr.Zero,entry,target,1u<<11,0,out blob,out err);
        try{
            if(hr<0)throw new Exception(err==IntPtr.Zero?"D3DCompile failed "+hr:Marshal.PtrToStringAnsi(Method<PtrFn>(err,3)(err)));
            if(err!=IntPtr.Zero){var msg=Marshal.PtrToStringAnsi(Method<PtrFn>(err,3)(err));if(!String.IsNullOrWhiteSpace(msg))Console.WriteLine(msg);}
            return checked((int)Method<SizeFn>(blob,4)(blob).ToUInt64());
        } finally {if(blob!=IntPtr.Zero)Marshal.Release(blob);if(err!=IntPtr.Zero)Marshal.Release(err);}
    }
}
"@
}
foreach($far in @('0.0','1.0')){
$h="#define UNITY_RAW_FAR_CLIP_VALUE $far`nfloat4x4 UNITY_MATRIX_P,UNITY_MATRIX_I_P,UNITY_MATRIX_I_V,UNITY_MATRIX_VP; float4 _ScreenSize;`n"+$body
$vs=[Sector17StarCompiler]::Run($h,'StarVertex','vs_5_0')
$ps=[Sector17StarCompiler]::Run($h,'StarFragment','ps_5_0')
"PASS D3DCompile vs_5_0 $vs bytes, ps_5_0 $ps bytes, raw far=$far"
}
