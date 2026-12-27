# CPU-only test of the actual original and current sensor loops with counted Transform reads.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$old=(git -C $root show b196177:Assets/Sector17/Runtime/LandWildlife.cs) -join "`n"
if($LASTEXITCODE -ne 0){throw 'Missing baseline commit b196177'}
$current=[IO.File]::ReadAllText((Join-Path $root 'Assets/Sector17/Runtime/LandWildlife.cs'))
$pattern='(?s)bool socialPanic=false, predator=false;\s*(.*?)\s*if\(game!=null && game\.NearFlame'
$before=[regex]::Match($old,$pattern);$after=[regex]::Match($current,$pattern)
if(!$before.Success -or !$after.Success){throw 'Sensor loop not found'}
$harness=@"
using System;
public static class FaunaSensorProbe {
enum WildlifeSpecies { RoeDeer, RedDeer, Boar, Wolf, Fox, Hare, Sheep, Pig, Cow, Goat, Chicken }
enum WildlifeMood { Idle, Forage, Walk, Alert, Flee }
struct Vector3 {
internal float x,y,z;
internal Vector3(float X,float Y,float Z){x=X;y=Y;z=Z;}
public static Vector3 operator-(Vector3 a,Vector3 b)=>new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);
public static Vector3 operator+(Vector3 a,Vector3 b)=>new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);
internal float sqrMagnitude=>x*x+y*y+z*z;
}
static class Mathf { internal static float Max(float a,float b)=>a>b?a:b; }
sealed class Root { internal Vector3 p; internal Vector3 position { get { reads++; return p;} } }
sealed class Animal { internal float Health; internal uint Group; internal WildlifeSpecies Species; internal WildlifeMood Mood; internal Vector3 Threat; internal Root Root; }
struct Result { internal Vector3 danger; internal float dist,alarm; internal bool socialPanic,predator; }
static long reads;
static Result Old(Animal[] landAnimals,Animal n,Vector3 pos,Vector3 observer,float alarm){
Vector3 danger=observer;float dist=(pos-observer).sqrMagnitude;
bool socialPanic=false,predator=false;
                __BASELINE_LOOP__

return new Result{danger=danger,dist=dist,alarm=alarm,socialPanic=socialPanic,predator=predator}; }
static Result New(Animal[] landAnimals,Animal n,Vector3 pos,Vector3 observer,float alarm){
Vector3 danger=observer;float dist=(pos-observer).sqrMagnitude;
bool socialPanic=false,predator=false;
                __CANDIDATE_LOOP__

return new Result{danger=danger,dist=dist,alarm=alarm,socialPanic=socialPanic,predator=predator}; }
static bool Bits(float a,float b)=>BitConverter.SingleToInt32Bits(a)==BitConverter.SingleToInt32Bits(b);
static void Assert(Result a,Result b){
if(!Bits(a.danger.x,b.danger.x)||!Bits(a.danger.y,b.danger.y)||!Bits(a.danger.z,b.danger.z)||!Bits(a.dist,b.dist)||!Bits(a.alarm,b.alarm)||a.socialPanic!=b.socialPanic||a.predator!=b.predator) throw new Exception("semantic mismatch");
}
static Random rng=new Random(93482);
static float V(float extent)=>((float)rng.NextDouble()*2-1)*extent;
static Vector3 P(float extent)=>new Vector3(V(extent),V(3),V(extent));
static void RunCase(Animal[] a,Vector3 o,float alarm,ref long oldReads,ref long newReads,ref int checks){
foreach(var n in a){reads=0;Result orig=Old(a,n,n.Root.p,o,alarm);oldReads+=reads;
reads=0;Result candidate=New(a,n,n.Root.p,o,alarm);newReads+=reads;Assert(orig,candidate);checks++;}
}
public static string Run(){
long one=0,two=0,herdOne=0,herdTwo=0;int comparisons=0,herdChecks=0;
for(int k=0;k<5000;k++){
int len=1+rng.Next(28);var a=new Animal[len];
for(int j=0;j<a.Length;j++){
var p=P(k%2==0?32:6);
a[j]=new Animal{Health=rng.Next(0,8)==0?0:100,Group=(uint)rng.Next(0,7),Species=(WildlifeSpecies)rng.Next(0,11),Mood=(WildlifeMood)rng.Next(0,5),Threat=p+P(20),Root=new Root{p=p}};}
if(k%4==0 && a.Length>=3){
a[0].Root.p=new Vector3(0,0,0);a[1].Root.p=new Vector3(9,0,0);a[2].Root.p=new Vector3(k%3==0?10:16,0,0);
a[1].Group=a[0].Group;a[1].Mood=WildlifeMood.Flee;a[2].Species=k%3==0?WildlifeSpecies.Fox:WildlifeSpecies.Wolf;
a[0].Species=WildlifeSpecies.Chicken;}
RunCase(a,P(20),12+V(7),ref one,ref two,ref comparisons);
}
for(int k=0;k<1000;k++){
var a=new Animal[28];
for(int j=0;j<28;j++){var p=new Vector3((j/4)*24+V(5),0,V(5));a[j]=new Animal{Health=100,Group=(uint)(j/4),Species=(WildlifeSpecies)((j/4)%11),Mood=k%7==0?WildlifeMood.Flee:WildlifeMood.Forage,Threat=p+P(4),Root=new Root{p=p}};}
RunCase(a,P(30),16,ref herdOne,ref herdTwo,ref herdChecks);
}
return comparisons+" mixed/single/boundary checks, Transform reads "+one+" -> "+two+"; "+herdChecks+" 28-animal grouped herd checks, reads "+herdOne+" -> "+herdTwo;
}
}
"@
$harness=$harness.Replace('__BASELINE_LOOP__',$before.Groups[1].Value).Replace('__CANDIDATE_LOOP__',$after.Groups[1].Value)
Add-Type -TypeDefinition $harness
[FaunaSensorProbe]::Run()
