using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    /// <summary>
    /// Single authoritative catalog for the existing playable Creature roster and local
    /// console test spawning. Imported rig/audio selection belongs to SCPVisualRegistry;
    /// interactive artifacts and machines belong to their encounter-specific systems.
    /// The seeded Specimens profile array is read-only here: its order and keys determine
    /// historical room variants. The world/faction spawn code still owns persistent actors.
    /// </summary>
    internal static class SCPRegistryManager
    {
        internal const int MaximumPerCommand=20, MaximumTestActors=60;
        static readonly string[] LegacyExtras={"243","3008-2","1048-A","017"};

        internal readonly struct SpawnSelection
        {
            internal readonly string Code;
            internal readonly SpecimenProfile Profile;
            internal string VisualCode=>SCPVisualRegistry.VisualCode(Code,Profile?.key);
            internal SpawnSelection(string code,SpecimenProfile profile){Code=code;Profile=profile;}
        }

        /// <summary>Resolve console tokens, not arbitrary archive entries/interactive stations.
        /// Duplicate legacy profiles resolve in historical order; the special 1048-A alias
        /// resolves its exact persistent profile key, not the normal bear or legacy C.</summary>
        internal static bool TryResolve(SpecimenProfile[] profiles,string token,out SpawnSelection selected)
        {
            selected=default;
            if(string.IsNullOrWhiteSpace(token))return false;
            string code=token.Trim().ToLowerInvariant();
            if(code.StartsWith("scp-",StringComparison.Ordinal))code=code.Substring(4);
            if(code.Length==0)return false;
            if(code.Length<3)code=code.PadLeft(3,'0');
            if(code=="017"){selected=new SpawnSelection("017",SectorGame.Shadow017Profile);return true;}
            if(code=="1048-a"){
                var replica=profiles==null?null:Array.Find(profiles,p=>p!=null&&p.key=="ld_builder_bear_a");
                if(replica==null)return false;
                selected=new SpawnSelection("1048-A",replica);return true;
            }
            var profile=profiles==null?null:Array.Find(profiles,p=>p!=null&&p.code==code);
            if(profile==null&&code!="243"&&code!="3008-2")return false;
            selected=new SpawnSelection(code,profile);
            return true;
        }

        /// <summary>Only accepted tokens, in existing completion order, without duplicates.
        /// The console calls this on demand; no Update polling or profile mutation.</summary>
        internal static IEnumerable<string> ConsoleCodes(SpecimenProfile[] profiles)
        {
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if(profiles!=null)foreach(var p in profiles)
                if(p!=null&&TryResolve(profiles,p.code,out var selected)&&seen.Add(selected.Code))yield return selected.Code;
            foreach(string extra in LegacyExtras)
                if(TryResolve(profiles,extra,out var selected)&&seen.Add(selected.Code))yield return selected.Code;
        }

        internal static bool ValidCount(int count)=>count>=1&&count<=MaximumPerCommand;

        /// <summary>Same local test actor authority as the old console, including guest-local
        /// tests; never grants permission to mutate a host save or persistent faction actor.
        /// Placement, physics, and roster registration use the existing Interior.SpawnAt.</summary>
        internal static int SpawnTestGroup(Interior encounter,Vector3 playerPosition,Vector3 playerForward,
            SpawnSelection selected,int count)
        {
            if(encounter==null||string.IsNullOrEmpty(selected.Code)||!ValidCount(count))return 0;
            string code=selected.Code;
            var file=selected.Profile;
            int free=MaximumTestActors;
            foreach(var creature in encounter.Creatures)if(creature!=null&&creature.TestSpawn)free--;
            int made=0;
            Physics.SyncTransforms();
            for(int row=0;row<6&&made<count&&made<free;row++)
            for(int i=0;i<13&&made<count&&made<free;i++)
            {
                float angle=(i%2==0?1:-1)*((i+1)/2)*18;
                var point=playerPosition+Quaternion.Euler(0,angle,0)*playerForward*(3.8f+row*1.35f);
                if(!Physics.Raycast(point+Vector3.up*1.7f,Vector3.down,out var hit,4,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.normal.y<.75f||
                    hit.collider is CharacterController||!Interior.Clear(playerPosition,hit.point))continue;
                float height=file==null?2.1f:Mathf.Clamp(file.height,.4f,2.71f);
                float radius=Mathf.Min(.49f,height*.44f);
                if(code=="017")radius=.2025f;
                if(Creature.RosterNextBody(code,out float nextHeight,out float nextRadius))
                {
                    height=Mathf.Max(nextHeight,2f*nextRadius+.02f);radius=nextRadius;
                }
                if(Creature.RosterSafeBody(code,out float safeHeight,out float safeRadius))
                {
                    height=safeHeight;radius=safeRadius;
                }
                if(Creature.Stage5Body(code,file,out float bodyHeight,out float bodyRadius))
                {
                    height=Mathf.Max(bodyHeight,2f*bodyRadius+.02f);radius=bodyRadius;
                }
                if(code=="682")
                {
                    var forward=Vector3.ProjectOnPlane(playerPosition-hit.point,Vector3.up).normalized;
                    if(Physics.CheckCapsule(hit.point+Vector3.up*.62f+forward*1.52f,
                        hit.point+Vector3.up*.62f-forward*1.60f,.52f,1<<8,QueryTriggerInteraction.Ignore))continue;
                }
                if(Physics.CheckCapsule(hit.point+Vector3.up*(radius+.05f),
                    hit.point+Vector3.up*(height-radius+.05f),radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                var mob=encounter.SpawnAt(hit.point,code,file);
                mob.TestSpawn=true;
                mob.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(playerPosition-hit.point,Vector3.up));
                Physics.SyncTransforms();
                made++;
            }
            return made;
        }

        /// <summary>Only console-created actors are deactivated and removed; regular room,
        /// quest and faction-owned creatures retain their existing lifetimes.</summary>
        internal static int RemoveTestActors(Interior encounter)
        {
            if(encounter==null)return 0;
            int removed=0;
            for(int i=encounter.Creatures.Count-1;i>=0;i--)
            {
                var creature=encounter.Creatures[i];
                if(creature==null||!creature.TestSpawn)continue;
                encounter.Creatures.RemoveAt(i);
                creature.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(creature.gameObject);
                removed++;
            }
            return removed;
        }
    }
}
