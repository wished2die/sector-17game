using System;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        int animalSerial;
        internal int SummonedLandCount {get{int n=0;foreach(var a in landAnimals)if(a.Summoned)n++;return n;}}
        internal WildlifeAnimal LastSummonedAnimal {get;private set;}
        internal int ClearSummonedLand(){
            int removed=0;
            for(int i=landAnimals.Count-1;i>=0;i--)if(landAnimals[i].Summoned){
                var a=landAnimals[i];a.Root.gameObject.SetActive(false);UnityEngine.Object.Destroy(a.Root.gameObject);landAnimals.RemoveAt(i);removed++;
            }
            LastSummonedAnimal=null;return removed;
        }
        // Open terrain near the starting post is deliberately outside procedural *natural*
        // habitats; a temporary field-test animal may use an unobstructed patch there.
        bool FieldAnimalGround(Vector2 p,bool temporary,out float h)
        {
            if(!temporary||Mathf.FloorToInt(p.x/Size)!=0||Mathf.FloorToInt(p.y/Size)!=0)return FaunaGround(p,out h);
            h=FaunaHeight(p);
            if(IsSketch){
                Sketch.Sample(p,out float w,out float r,out float t);
                if(w> -1.2f||t> -1.5f||h<SketchRegion.WaterLevel+.2f)return false;
            }
            float dx=FaunaHeight(p+Vector2.right*1.5f)-h,dz=FaunaHeight(p+Vector2.up*1.5f)-h;
            return dx*dx+dz*dz<1.24f;
        }
        static readonly float[] FaunaCallYaw={0,24,-24,46,-46,72,-72,99,-99,132,-132,169,-169};
        internal WildlifeAnimal SummonTestAnimal(WildlifeSpecies species,int morph,Vector3 observer,Vector3 forward)
        {
            float above=observer.y-FaunaHeight(FlatFauna(observer));
            if(above< -2.6f||above>12||InMetroBore(observer))return null;
            forward.y=0;forward=forward.sqrMagnitude>.001f?forward.normalized:Vector3.forward;
            float radius=FaunaSize(species);
            foreach(float range in FaunaCallRange)foreach(float yaw in FaunaCallYaw){
                var v=observer+Quaternion.Euler(0,yaw,0)*forward*range;var p=FlatFauna(v);
                if(!FaunaLoaded(p)||!FieldAnimalGround(p,true,out float y)||!SpawnFree(p,y,radius))continue;
                v.y=y;
                if(Mathf.Abs(v.y-observer.y)>range*.65f)continue;
                // Do not call through a wall, into a stall, or under a low roof.
                if(Physics.Linecast(observer+Vector3.up*1.35f,v+Vector3.up*(radius+.35f),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                    Physics.Raycast(v+Vector3.up*.42f,Vector3.up,1.9f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                bool clear=true;
                foreach(var a in landAnimals)if((a.Root.position-v).sqrMagnitude<2.1f*2.1f){clear=false;break;}
                if(!clear)continue;
                // Only an older test animal may be replaced; natural group membership is never edited.
                if(SummonedLandCount>=MaxSummonedLandFauna){
                    int oldest=landAnimals.FindIndex(a=>a.Summoned);
                    if(oldest>=0){var prior=landAnimals[oldest];prior.Root.gameObject.SetActive(false);UnityEngine.Object.Destroy(prior.Root.gameObject);landAnimals.RemoveAt(oldest);}
                }
                int serial=++animalSerial;
                var home=new WildlifeHome{Center=p,Count=1,Species=species,Key=WorldLayout.Hash(seed,serial,(int)species,74811)};
                var result=CreateFieldAnimal(home,v,0,0,morph);
                // Face across the sightline and permit a moment to inspect the silhouette.
                result.Root.rotation=Quaternion.LookRotation(Quaternion.Euler(0,65,0)*(-forward));
                result.Summoned=true;result.Sense=2.6f;result.StateTime=2.3f;result.Mood=WildlifeMood.Idle;result.Pose();
                LastSummonedAnimal=result;return result;
            }
            return null;
        }
        static readonly float[] FaunaCallRange={6f,8.5f,11.3f,14.4f};
    }

    internal sealed partial class SectorGame
    {
        internal static readonly string[] SummonAnimalEnglish={
            "roe","deer","boar","wolf","fox","hare","sheep","ram","pig","cow","goat","chicken","hen","rooster","raven","magpie","sandpiper","butterfly"};
        internal static readonly string[] SummonAnimalRussian={
            "косуля","олень","кабан","волк","лиса","заяц","овца","баран","свинья","корова","коза","курица","наседка","петух","ворон","сорока","кулик","бабочка"};
        const string AnimalUse="summon car [jeep|pickup|rustcar] · summon <животное>: roe, deer, boar, wolf, fox, hare, sheep, ram, pig, cow, goat, chicken, hen, rooster, raven, magpie, sandpiper, butterfly. Tab перебирает варианты, Enter вызывает.";
        string SummonWorldCommand(string[] args)
        {
            if(args.Length<2)return AnimalUse;
            if(CarCommandTarget(args[1]))return SummonCarCommand(args);
            if(args.Length!=2)return AnimalUse;
            string token=args[1];
            int i=Array.IndexOf(SummonAnimalRussian,token);
            if(i>=0)token=SummonAnimalEnglish[i];
            if(token=="лисица")token="fox";
            if(token=="козёл"||token=="козел")token="goat";
            if(token=="поросёнок"||token=="поросенок")token="pig";
            if(!started||world==null||Indoor)return "Вызов животных доступен на открытой поверхности.";
            if(token=="raven"||token=="magpie"||token=="sandpiper"||token=="butterfly")return SummonAmbientSpecies(token);
            int kind=Array.IndexOf(FaunaTokens,token),morph=-1;
            if(kind<0)return AnimalUse;
            if(token=="ram"||token=="sheep"){kind=(int)WildlifeSpecies.Sheep;morph=token=="ram"?0:1;}
            else if(token=="chicken"||token=="rooster"||token=="hen"){kind=(int)WildlifeSpecies.Chicken;morph=token=="rooster"?0:1;}
            var animal=world.SummonTestAnimal((WildlifeSpecies)kind,morph,PlayerPosition,eye.transform.forward);
            if(animal==null)return "Рядом нет сухого свободного места в пределах видимости. Выйди на поляну или к обочине.";
            string label=token=="ram"?"Баран":token=="sheep"?"Овца":token=="rooster"?"Петух":token=="hen"||token=="chicken"?"Курица":FaunaNames[kind];
            return label+": вызов, "+Mathf.RoundToInt(Vector3.Distance(PlayerPosition,animal.Root.position))+" м.";
        }
        string RemoveTestAnimals(string[] args)
        {
            if(args.Length!=2)return "Используйте despawn animals.";
            if(world==null)return "Нет активного мира.";
            return "Убрано тестовых животных: "+(world.ClearSummonedLand()+ClearSummonedAmbient())+".";
        }
    }
}
