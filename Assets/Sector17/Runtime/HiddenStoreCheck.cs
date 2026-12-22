using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static bool ShopClue(string value) =>
            !string.IsNullOrEmpty(value) &&
            (value.IndexOf("3008",StringComparison.OrdinalIgnoreCase)>=0 ||
             value.IndexOf("аномал",StringComparison.OrdinalIgnoreCase)>=0 ||
             value.IndexOf("anomal",StringComparison.OrdinalIgnoreCase)>=0 ||
             value.IndexOf("портал",StringComparison.OrdinalIgnoreCase)>=0);

        static string ShopLayoutProof(ZoneWorld w)
        {
            var entries = new List<string>();
            foreach (var plot in w.CityShops)
                entries.Add(plot.SiteIndex+" | "+plot.Cell+" | "+plot.Key+" | "+plot.Variant+" | "+
                    plot.Front.ToString("F4")+" | "+w.IsAnomalousShop(plot.Key));
            entries.Sort(StringComparer.Ordinal);
            return string.Join("\n",entries);
        }

        // Include art, signals and collision, but not the chunk transform or world-space pose.
        static string ShopFacadeProof(Transform root, out bool neutral)
        {
            var rows=new StringBuilder(); bool plain=true;
            void Visit(Transform t)
            {
                rows.Append('(').Append(t.name);
                plain &= !ShopClue(t.name);
                if(t!=root) rows.Append(t.localPosition.ToString("F3")).Append(t.localRotation.eulerAngles.ToString("F2")).Append(t.localScale.ToString("F3"));
                var mesh=t.GetComponent<MeshFilter>();
                if(mesh && mesh.sharedMesh)rows.Append("mesh:").Append(mesh.sharedMesh.vertexCount);
                var renderer=t.GetComponent<Renderer>();
                if(renderer)
                {
                    rows.Append("renderer:").Append(renderer.GetType().Name).Append('/').Append(renderer.enabled);
                    foreach(var material in renderer.sharedMaterials)
                    {
                        if(!material){rows.Append("null;");continue;}
                        rows.Append(material.name).Append(':').Append(material.shader.name).Append(';');
                        if(material.HasProperty("_Color"))rows.Append(ColorUtility.ToHtmlStringRGBA(material.GetColor("_Color")));
                        if(material.HasProperty("_BaseColor"))rows.Append(ColorUtility.ToHtmlStringRGBA(material.GetColor("_BaseColor")));
                    }
                }
                var sign=t.GetComponent<TextMesh>();
                if(sign){rows.Append("sign:").Append(sign.text);plain &= !ShopClue(sign.text);}
                var coll=t.GetComponent<Collider>();
                if(coll)rows.Append(coll.GetType().Name).Append(':').Append(coll.isTrigger).Append(':').Append(t.gameObject.layer);
                for(int i=0;i<t.childCount;i++)Visit(t.GetChild(i));
                rows.Append(')');
            }
            Visit(root);neutral=plain;return rows.ToString();
        }

        bool ShopPressFrom(Vector3 feet,Interaction entry)
        {
            if(entry==null)return false;
            var targetPoint=entry.transform.position;
            var ray=targetPoint-feet;
            Teleport(feet,Mathf.Atan2(ray.x,ray.z)*Mathf.Rad2Deg);
            ray=targetPoint-eye.transform.position;
            pitch=-Mathf.Atan2(ray.y,Mathf.Sqrt(ray.x*ray.x+ray.z*ray.z))*Mathf.Rad2Deg;
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Physics.SyncTransforms();
            var hit=FindInteraction();
            if(hit!=entry)return false;
            AdvanceInteraction(hit,true,true,.02f);
            if(hit.Hold>0 && holding==hit)AdvanceInteraction(hit,false,true,4+hit.Hold);
            return true;
        }

        bool ShopPlayerExit(Vector3 street)
        {
            if(!Indoor || interior==null)return false;
            var arrival=interior.Entrance;
            var exit=Array.Find(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Exit &&
                i.gameObject.activeInHierarchy && Vector3.Distance(i.transform.position,arrival)<15);
            if(exit==null)return false;
            var inward=arrival-exit.transform.position;inward.y=0;
            Vector3 near=exit.transform.position+inward.normalized*1.6f;
            near.y=arrival.y;
            bool pressed=ShopPressFrom(arrival,exit)||ShopPressFrom(near,exit);
            return pressed && !Indoor && Vector3.Distance(PlayerPosition,street)<.45f;
        }

        IEnumerator VerifyHiddenStore()
        {
            const string tag="hidden storefront: ";
            if(world==null || world.TerrainVersion<2)
            {Check(false,tag+"verification runs in a detailed expedition");yield break;}
            Check(!world.HasHiddenShops && world.CityShops.Count==0,tag+"a pre-shop V2 expedition keeps its existing map when continued");
            int priorShopVersion=verifyShopVersion;verifyShopVersion=1;
            try
            {
            Begin(910173,AntiMemory,newWorld:true,respawn:true);
            string before=ShopLayoutProof(world);
            bool disk=SaveDisk.Write(state);
            int seed=state.seed;
            Begin(seed,-1,respawn:true);
            Check(disk && world.HasHiddenShops && state.shopVersion>=1 && before==ShopLayoutProof(world),tag+"Continue regenerates the same lots, street approaches, facades and hidden shop");
            var shops=world.CityShops;
            int special=-1,peer=-1,count=0;
            var streets=new HashSet<Vector2Int>();var districts=new HashSet<int>();
            var keys=new HashSet<string>();
            bool dry=true,ready=true;
            for(int i=0;i<shops.Count;i++)
            {
                var s=shops[i];
                if(world.IsAnomalousShop(s.Key)){count++;special=i;}
                dry &= world.Sketch.Water(FlatPoint(s.Front))<0;
                ready &= s.SiteIndex>=1 && s.SiteIndex<=3 && SketchSites.Parcel(s.Cell)==s.SiteIndex &&
                    !ShopClue(s.Key) && streets.Add(s.Cell) && keys.Add(s.Key);
                districts.Add(s.SiteIndex);
            }
            Check(count==1 && shops.Count>=6 && districts.Count==3 && ready && dry,
                tag+"all three cities have dry, distinct small-shop lots, with one and only one anomalous entrance");
            if(special<0 || shops.Count<2)yield break;

            for(int i=0;i<shops.Count;i++)if(i!=special && shops[i].Variant==shops[special].Variant){peer=i;break;}
            bool matching=peer>=0;
            if(peer<0)peer=(special+1)%shops.Count;
            string[] exterior=new string[2];bool[] neutral=new bool[2];
            string[] labels=new string[2];float[] holds=new float[2];
            int[] exVariants=new int[2];string[] itemScripts=new string[2];
            for(int pass=0;pass<2;pass++)
            {
                bool hidden=pass==1;
                var plot=shops[hidden?special:peer];
                world.LoadAround(plot.Front,true);Physics.SyncTransforms();
                var doors=Array.FindAll(generated.GetComponentsInChildren<Interaction>(),i=>i.Key==plot.Key && i.Kind==ActionKind.Enter &&
                    i.Code=="retail" && i.gameObject.activeInHierarchy);
                var door=doors.Length==1?doors[0]:null;
                bool grounded=Array.Exists(Physics.RaycastAll(plot.Front+Vector3.up*1.25f,Vector3.down,2.4f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore), hit=>hit.collider.GetComponent<BenchGround>() || hit.collider.gameObject.layer==8);
                Check(door!=null && grounded,tag+(hidden?"selected":"ordinary")+" shop streams a single door on a solid street");
                if(door==null)continue;
                exterior[pass]=ShopFacadeProof(door.transform.parent,out neutral[pass]);
                labels[pass]=door.Label;holds[pass]=door.Hold;exVariants[pass]=door.Variant;itemScripts[pass]=door.Item;
                bool knownBefore=known.Contains("3008");
                bool pressed=ShopPressFrom(plot.Front,door);
                Check(pressed && interior!=null && location==(hidden?Location.Store:Location.Retail) &&
                    (hidden?known.Contains("3008"):knownBefore==known.Contains("3008")),
                    tag+(hidden?"an ordinary-looking door enters the real SCP-3008":"a look-and-interact press enters a normal retail room without discovering SCP-3008"));
                if(interior!=null)
                {
                    int halls=0;
                    foreach(var t in generated.GetComponentsInChildren<Transform>())
                        if(t.name.StartsWith("Зал ",StringComparison.Ordinal))halls++;
                    bool bounded=true;
                    if(!hidden)
                    {
                        Vector3 room=interior.Entrance+Vector3.up*.92f;
                        foreach(var direction in new[]{Vector3.right,Vector3.left,Vector3.forward,Vector3.back})
                            bounded &= Physics.Raycast(room,direction,18,1<<8,QueryTriggerInteraction.Ignore);
                    }
                    Check(hidden?halls>=8:halls==0 && bounded,tag+(hidden?"the existing procedural showroom grid is live":"the ordinary room ends at physical walls on every side, with no SCP hall streamer"));
                    Check(ShopPlayerExit(plot.Front),tag+(hidden?"SCP exit":"shop exit")+" is usable and returns to the same street");
                    if(Indoor)Leave();
                }
            }
            // If the active world has no ordinary shop of this facade variant, compare against one in another seed below.
            string peerProof=matching?exterior[0]:null;
            var spreadDistricts=new HashSet<int>();var spreadCells=new HashSet<Vector2Int>();
            bool multiSafe=true;int seeds=0;
            foreach(int alternate in new[]{-30521,472184,803811,917331,1960811,4243,11703,3009,41093,67924})
            {
                var stage=new GameObject("QA: layout only");stage.SetActive(false);
                var w=new ZoneWorld(this,art,stage.transform,alternate,true,2,1);
                try
                {
                    int rolls=0;var unique=new HashSet<string>();
                    foreach(var lot in w.CityShops)
                    {
                        bool otherAnomaly=w.IsAnomalousShop(lot.Key);
                        multiSafe &= w.Sketch.Water(FlatPoint(lot.Front))<0 && SketchSites.Parcel(lot.Cell)==lot.SiteIndex &&
                            lot.SiteIndex>=1 && lot.SiteIndex<=3 && unique.Add(lot.Key);
                        if(otherAnomaly){rolls++;spreadDistricts.Add(lot.SiteIndex);spreadCells.Add(lot.Cell);}
                        else if(peerProof==null && lot.Variant==shops[special].Variant)
                        {
                            w.LoadAround(lot.Front,true);
                            var alternateDoor=Array.Find(stage.GetComponentsInChildren<Interaction>(true),
                                d=>d.Code=="retail" && d.Key==lot.Key && d.Kind==ActionKind.Enter);
                            if(alternateDoor)
                            {
                                string stamp=ShopFacadeProof(alternateDoor.transform.parent,out bool clean);
                                if(clean)peerProof=stamp;
                            }
                        }
                    }
                    multiSafe &= rolls==1 && w.CityShops.Count>=6;
                    seeds++;
                }
                finally{w.Dispose();Destroy(stage);}
                yield return null;
                if(seeds>=4 && spreadDistricts.Count>=2 && spreadCells.Count>=3 && peerProof!=null)break;
            }
            Check(multiSafe && seeds>=4 && spreadDistricts.Count>=2 && spreadCells.Count>=3,
                tag+"independent worlds each reserve exactly one dry city entrance; the selected city and lot change with the seed");
            Check(peerProof!=null && exterior[1]!=null && neutral[0] && neutral[1] && peerProof==exterior[1] &&
                labels[0]=="Открыть дверь" && labels[0]==labels[1] && Mathf.Approximately(holds[0],holds[1]) &&
                exVariants[0]==exVariants[1] && itemScripts[0]==itemScripts[1],
                tag+"matching ordinary and special facades have identical meshes, materials, signs, prompt and colliders");

            SketchChart();
            bool unmarked=atlasSpots!=null && !Array.Exists(atlasSpots,s=>s.Kind==SiteKind.Store || ShopClue(s.Name) || ShopClue(s.Badge)) &&
                !chartMarks.Exists(m=>m.Kind==SiteKind.Store);
            var anchor=SketchSites.Points[1].Cell;
            world.LoadAround(world.SiteCenter(anchor.x,anchor.y),true);Physics.SyncTransforms();
            bool previousDoor=Array.Exists(generated.GetComponentsInChildren<Interaction>(),i=>i.Kind==ActionKind.Enter &&
                i.Variant==(int)SiteKind.Store && i.Code!="retail");
            Check(unmarked && !previousDoor,tag+"neither the city atlas nor the former warehouse discloses a second destination");
            yield return null;
            }
            finally { verifyShopVersion=priorShopVersion; }
        }
    }
}
