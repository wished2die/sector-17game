using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string ScpRegistryProof="SCP registry: ";
        IEnumerator VerifyScpRegistry()
        {
            if(!verifying||!SaveDisk.TestMode){Check(false,ScpRegistryProof+"isolated runner required");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"Sector17-Registry-"+Guid.NewGuid().ToString("N"));
            GameObject fixture=null;
            Transform oldPawn=null;
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
                if(!OpenWildFixture(1,781433)){Check(false,ScpRegistryProof+"disposable world");yield break;}
                yield return null;
                Open(Panel.Console);
                var originals=Profiles.ToArray();
                var keys=Profiles.Select(p=>p.key).ToArray();
                var codes=SCPRegistryManager.ConsoleCodes(Profiles).ToArray();
                var listed=new SortedSet<string>(RunCommand("mobs").Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries),StringComparer.Ordinal);
                Check(codes.Length==codes.Distinct(StringComparer.OrdinalIgnoreCase).Count()&&listed.SetEquals(codes)&&
                    codes.All(code=>SCPRegistryManager.TryResolve(Profiles,code,out _)),ScpRegistryProof+"one accepted catalog drives list and resolver");
                Check(SCPRegistryManager.TryResolve(Profiles,"SCP-17",out var child)&&ReferenceEquals(child.Profile,Shadow017Profile)&&
                    SCPRegistryManager.TryResolve(Profiles,"SCP-1048-a",out var replica)&&replica.Profile.key=="ld_builder_bear_a"&&
                    SCPRegistryManager.TryResolve(Profiles,"1048",out var normal)&&normal.Profile.key=="ld_builder_bear"&&
                    Creature.Stage5Type("1048",Array.Find(Profiles,p=>p.key=="ld_builder_bear_c"))==Stage5Kind.Other,
                    ScpRegistryProof+"017 curated profile and 1048 variants preserve original keys and C");
                Check(!SCPRegistryManager.TryResolve(Profiles,"SCP-914",out _)&&!SCPRegistryManager.TryResolve(Profiles,"invalid",out _)&&
                    !SCPRegistryManager.TryResolve(Profiles,"scp-",out _)&&!SCPRegistryManager.TryResolve(Profiles,"",out _)&&
                    !SCPRegistryManager.TryResolve(Array.Empty<SpecimenProfile>(),"1048-a",out _),
                    ScpRegistryProof+"not every SCP archive/interactive machine is a spawnable creature; missing A cannot fall back");
                int frame=Time.frameCount+40;
                Check(ConsoleCompleted("spawn scp-1048-a","spawn scp-1048-A",ref frame)&&
                    ConsoleCompleted("spawn scp-017","spawn scp-017",ref frame),ScpRegistryProof+"Tab completion uses canonical aliases");
                // Actual collider-backed test arena, well outside any authored encounter.
                // Keep the real player controller, save and world unchanged; substitute only
                // the console placement reference as in CreativeCheck. World simulation is paused.
                fixture=new GameObject("QA only | SCP registry");
                fixture.transform.position=new Vector3(0,1000,0);
                var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.layer=8;floor.transform.SetParent(fixture.transform,false);
                floor.transform.localPosition=new Vector3(0,-.15f,0);floor.transform.localScale=new Vector3(30,.3f,30);
                oldPawn=pawn;var anchor=new GameObject("QA console origin").transform;
                anchor.SetParent(fixture.transform,false);anchor.localPosition=new Vector3(0,.15f,0);pawn=anchor;
                Physics.SyncTransforms();
                var encounter=Encounter;
                int baseline=encounter.Creatures.Count;
                var sceneResident=encounter.SpawnAt(anchor.position+Vector3.back*12f,"243");
                // Existing permission: local test spawning does not require creative mode.
                bool oldCreative=creativeMode;creativeMode=false;
                try
                {
                    RunCommand("spawn not-a-scp");RunCommand("spawn 173 21");RunCommand("spawn 914");
                    Check(encounter.Creatures.Count==baseline+1&&SCPRegistryManager.SpawnTestGroup(encounter,anchor.position,anchor.forward,child,0)==0&&
                        SCPRegistryManager.SpawnTestGroup(encounter,anchor.position,anchor.forward,child,21)==0,
                        ScpRegistryProof+"invalid number and invalid count do not allocate actors");
                    for(int clip=-1;clip<3;clip++)
                        Check(LureClip(clip) && LureClip(clip).length>0,ScpRegistryProof+"939 radio and D archive "+clip);
                    var quiet=NoiseEvent.Step(Vector3.zero,true,false);
                    var walk=NoiseEvent.Step(Vector3.zero,false,false);
                    var run=NoiseEvent.Step(Vector3.zero,false,true);
                    var shot=new NoiseEvent(NoiseSource.Shot,Vector3.zero,60,1);
                    Check(quiet.Gain(1)<walk.Gain(1) && walk.Gain(1)<run.Gain(1) && run.Gain(1)<shot.Gain(1) &&
                        quiet.Gain(3)==0 && walk.Gain(10)>0 && walk.Gain(14)==0 && shot.AlertPack,
                        ScpRegistryProof+"939 acoustic priorities and limits");
                    Check(RunCommand("mobs").Contains("939") && RunCommand("мобы").Contains("939"),ScpRegistryProof+"939 listed");
                    foreach(var pair in new[]{("spawn 939",1),("spawn SCP-939",1),("spawn 939 3",3),("спавн 939 2",2),("spawn 939 21",0)})
                    {
                        RunCommand(pair.Item1);
                        Check(encounter.Creatures.Count(c=>c && c.Code=="939" && c.TestSpawn)==pair.Item2,ScpRegistryProof+pair.Item1);
                        RunCommand(pair.Item2==2?"убрать":"despawn");
                        Check(encounter.Creatures.Count==baseline+1 && sceneResident && !sceneResident.TestSpawn,
                            ScpRegistryProof+"939 cleanup protects residents");
                        Physics.SyncTransforms();
                    }
                    string[] playable={"096","173","049","049-2","106","939","682","1048","1048-A","017","280","966","529","2295","524"};
                    foreach(string code in playable)
                    {
                        RunCommand("spawn SCP-"+code);
                        var created=encounter.Creatures.Where(c=>c&&c.TestSpawn).ToArray();
                        bool valid=created.Length==1&&created[0].Code==code&&created[0].GetComponent<CharacterController>();
                        if(valid){
                            var c=created[0];
                            if(code=="096")valid=c.GetComponentInChildren<Shy096Rig>()&&c.GetComponent<CharacterController>().height>=3.9f;
                            else valid=c.RosterVisual&&c.RosterVisual.Valid&&c.RosterVisual.sourceCode==code;
                        }
                        Check(valid,ScpRegistryProof+"actual console spawn "+code+" uses existing model and gameplay controller");
                        RunCommand("despawn");
                        Check(encounter.Creatures.Count==baseline+1&&encounter.Creatures.Contains(sceneResident)&&sceneResident.gameObject.activeSelf,
                            ScpRegistryProof+"despawn "+code+" removes only local test actor");
                        Physics.SyncTransforms();
                    }
                    Check(Profiles.SequenceEqual(originals)&&Profiles.Select(p=>p.key).SequenceEqual(keys),
                        ScpRegistryProof+"original profile objects, array order and save keys unchanged");
                }
                finally
                {
                    creativeMode=oldCreative;
                    SCPRegistryManager.RemoveTestActors(encounter);
                    encounter.Creatures.Remove(sceneResident);
                    if(sceneResident){sceneResident.gameObject.SetActive(false);Destroy(sceneResident.gameObject);}
                }
            }
            finally
            {
                if(oldPawn)pawn=oldPawn;
                if(fixture){fixture.SetActive(false);Destroy(fixture);}
                Physics.SyncTransforms();
                if(started)BackToTitle();
                SaveDisk.SlotTestDirectory=oldDir;
            }
        }
    }
}
