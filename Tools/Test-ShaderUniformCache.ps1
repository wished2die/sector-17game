# CPU-only state oracle: compile the exact original/candidate uniform writers with mock materials.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
function Source($file,$original){
    if($original){$s=(git -C $root show "b196177:$file") -join "`n";if($LASTEXITCODE -ne 0){throw 'Missing baseline b196177'};return $s}
    [IO.File]::ReadAllText((Join-Path $root $file))
}
function District($original){
    $s=Source 'Assets/Sector17/Runtime/DistrictVista.cs' $original
    $start=if($original){'for\(int z=0;z<5;z\+\+\)'}else{'bool rowsChanged=!districtUniformsReady;\s*for\(int z=0;z<5;z\+\+\)'}
    $m=[regex]::Match($s,'(?s)('+ $start +'.*?)\s*UrbanFarCount=0;')
    if(!$m.Success){throw 'District uniform block not found'}
    $m.Groups[1].Value
}
function Vfx($original){
    $s=Source 'Assets/Sector17/Runtime/RustVfxBank.cs' $original
    $m=[regex]::Match($s,'(?s)public static class RustVfxLighting\s*\{(.*)\r?\n    \}\s*\}\s*$')
    if(!$m.Success){throw 'VFX class not found'}
    $m.Groups[1].Value.Replace('static void Reset','public static void Reset')
}
$h=@"
using System;
using System.Collections.Generic;
class Shader { public static float Value; public static long Writes; public static int PropertyToID(string s)=>s=="_Rows"?1:s=="_Origin"?2:3; public static void SetGlobalFloat(int id,float v){Value=v;Writes++;} }
class Mathf { public static float Clamp01(float x)=>x<0?0:x>1?1:x; }
public enum RuntimeInitializeLoadType { SubsystemRegistration }
public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType unused){} }
struct Vector2Int : IEquatable<Vector2Int>{internal int x,y;internal Vector2Int(int a,int b){x=a;y=b;}public static Vector2Int operator+(Vector2Int a,Vector2Int b)=>new Vector2Int(a.x+b.x,a.y+b.y);public bool Equals(Vector2Int p)=>x==p.x&&y==p.y;public override bool Equals(object p)=>p is Vector2Int q&&Equals(q);public override int GetHashCode()=>unchecked(x*31+y);}
struct Vector4 : IEquatable<Vector4>{internal float x,y,z,w;internal Vector4(float a,float b,float c,float d){x=a;y=b;z=c;w=d;}public bool Equals(Vector4 p)=>x.Equals(p.x)&&y.Equals(p.y)&&z.Equals(p.z)&&w.Equals(p.w);}
class Material{internal float[] Rows;internal Vector4 Origin;internal int Writes;internal void SetFloatArray(string id,float[] v)=>SetFloatArray(Shader.PropertyToID(id),v);internal void SetVector(string id,Vector4 v)=>SetVector(Shader.PropertyToID(id),v);internal void SetFloatArray(int id,float[] v){Rows=(float[])v.Clone();Writes++;}internal void SetVector(int id,Vector4 v){Origin=v;Writes++;}}
class OldDistrict{
 internal Material districtView=new Material();readonly float[] loadedRows=new float[5]; const int Size=48;internal float StructureRange=26250;internal Dictionary<Vector2Int,int> chunks;
 internal void Update(Vector2Int cell){__DISTRICT_OLD__}
}
class NewDistrict{
 internal Material districtView=new Material();readonly float[] loadedRows=new float[5];const int Size=48;internal float StructureRange=26250;internal Dictionary<Vector2Int,int> chunks;
 static readonly int DistrictRowsId=Shader.PropertyToID("_Rows"),DistrictOriginId=Shader.PropertyToID("_Origin");Vector4 loadedOrigin;bool districtUniformsReady;
 internal void Reset(){districtView=new Material();districtUniformsReady=false;}
 internal void Update(Vector2Int cell){__DISTRICT_NEW__}
}
class OldVfx{__VFX_OLD__}
class NewVfx{__VFX_NEW__}
public static class ShaderCacheProbe{
 public static string Run(){
  var rng=new Random(731923);var cells=new Dictionary<Vector2Int,int>();var a=new OldDistrict{chunks=cells};var b=new NewDistrict{chunks=cells};long oldDistrict=0,newDistrict=0,oldVfx=0,newVfx=0;var center=new Vector2Int(0,0);
  for(int n=0;n<20000;n++){
   if(n%223==0){oldDistrict+=a.districtView.Writes;newDistrict+=b.districtView.Writes;a.districtView=new Material();b.Reset();}
   if(n%117==0)center=new Vector2Int(rng.Next(-12,13),rng.Next(-12,13));
   if(n%91==0){float range=rng.Next(400,26251);a.StructureRange=b.StructureRange=range;}
   if(n%3==0){var c=center+new Vector2Int(rng.Next(-9,10),rng.Next(-9,10));if(cells.ContainsKey(c))cells.Remove(c);else cells[c]=1;}
   a.Update(center);b.Update(center);
   for(int i=0;i<5;i++)if(a.districtView.Rows[i]!=b.districtView.Rows[i])throw new Exception("row mismatch "+n);
   if(!a.districtView.Origin.Equals(b.districtView.Origin))throw new Exception("origin mismatch "+n);
  }
  oldDistrict+=a.districtView.Writes;newDistrict+=b.districtView.Writes;
  var inputs=new float[120000];var expected=new float[inputs.Length];
  for(int i=0;i<inputs.Length;i++)inputs[i]=i%1759==0?float.NaN:i%80<35?0f:i%80<60?1f:(float)rng.NextDouble()*1.5f-.25f;
  Shader.Writes=0;OldVfx.Reset();for(int i=0;i<inputs.Length;i++){if(i%999==0)OldVfx.Reset();OldVfx.SetDaylight(inputs[i]);expected[i]=Shader.Value;}oldVfx=Shader.Writes;
  Shader.Writes=0;NewVfx.Reset();for(int i=0;i<inputs.Length;i++){if(i%999==0)NewVfx.Reset();NewVfx.SetDaylight(inputs[i]);if(!Shader.Value.Equals(expected[i]))throw new Exception("VFX mismatch "+i);}newVfx=Shader.Writes;
  return "PASS 20000 district events, writes "+oldDistrict+" -> "+newDistrict+"; 120000 VFX inputs incl resets/clamp/NaN, writes "+oldVfx+" -> "+newVfx;
 }
}
"@
# Exact original/candidate bodies (only replace names/visibility for the test harness).
$h=$h.Replace('__DISTRICT_OLD__',(District $true)).Replace('__DISTRICT_NEW__',(District $false)).Replace('__VFX_OLD__',(Vfx $true)).Replace('__VFX_NEW__',(Vfx $false))
Add-Type -TypeDefinition $h
[ShaderCacheProbe]::Run()
