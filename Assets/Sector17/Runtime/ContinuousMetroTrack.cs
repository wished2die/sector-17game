using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        const int TubeBlock=96;
        // Eligibility is defined alongside the station geometry.
        Dictionary<Vector2Int,List<int>> tunnelIndex;
        readonly Dictionary<Vector2Int,Transform> tunnelBlocks=new Dictionary<Vector2Int,Transform>();
        readonly List<Vector2Int> tunnelUnload=new List<Vector2Int>();
        readonly Dictionary<int,Transform> activeMetroHalls=new Dictionary<int,Transform>();
        Vector2Int lastTube=new Vector2Int(int.MinValue,int.MinValue);
        Vector2Int TubeCell(Vector3 p)=>new Vector2Int(Mathf.FloorToInt(p.x/TubeBlock),Mathf.FloorToInt(p.z/TubeBlock));
        void InitTube(){
            if(tunnelIndex!=null||!MetroWalkable)return;
            tunnelIndex=new Dictionary<Vector2Int,List<int>>();
            var n=Metro;var nodes=n.Nodes;
            for(int i=1;i<nodes.Length;i++){
                if(n.OpenHall[i])continue;
                var key=TubeCell((nodes[i]+nodes[i-1])*.5f);
                if(!tunnelIndex.TryGetValue(key,out var l)){l=new List<int>();tunnelIndex.Add(key,l);}l.Add(i);
            }
        }
        internal void RefreshMetroTube(Vector3 eye){
            if(!MetroWalkable)return;InitTube();var c=TubeCell(eye);if(c==lastTube)return;lastTube=c;
            // The same station hall must be present for pedestrians and through trains, even while the
            // latter ride under a distant city whose expensive surface district has not streamed yet.
            foreach(var pair in metroSurface){
                var sc=TubeCell(pair.Value.Center);bool near=Mathf.Abs(c.x-sc.x)<=2&&Mathf.Abs(c.y-sc.y)<=2;
                if(activeMetroHalls.TryGetValue(pair.Key,out var hall)){
                    if(!near){hall.gameObject.SetActive(false);Object.Destroy(hall.gameObject);activeMetroHalls.Remove(pair.Key);}
                }else if(near)activeMetroHalls.Add(pair.Key,BuildContinuousEntrance(root,Vector3.zero,pair.Value));
            }
            tunnelUnload.Clear();
            foreach(var pair in tunnelBlocks)if(Mathf.Abs(pair.Key.x-c.x)>2||Mathf.Abs(pair.Key.y-c.y)>2)tunnelUnload.Add(pair.Key);
            foreach(var k in tunnelUnload){DropTube(tunnelBlocks[k]);tunnelBlocks.Remove(k);}
            for(int j=-2;j<=2;j++)for(int i=-2;i<=2;i++){var k=c+new Vector2Int(i,j);
                if(!tunnelBlocks.ContainsKey(k)&&tunnelIndex.TryGetValue(k,out var spans))tunnelBlocks.Add(k,BuildTubeBlock(k,spans));}
        }
        internal bool InMetroBore(Vector3 p){
            if(!MetroWalkable||tunnelIndex==null)return false;
            foreach(var s in metroSurface.Values){var q=p-s.Center;float z=Vector3.Dot(q,s.Axis);var r=new Vector3(s.Right.x,0,s.Right.y);
                if(z>-7&&z<34&&Vector3.Dot(q,r)>-6.1f&&Vector3.Dot(q,r)<21.8f&&q.y>-MetroDrop-2.7f&&q.y<4f)return true;}
            var key=TubeCell(p);var nodes=Metro.Nodes;
            for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)if(tunnelIndex.TryGetValue(key+new Vector2Int(i,j),out var spans))
                foreach(int n in spans){Vector3 a=nodes[n-1],d=nodes[n]-a;float f=Mathf.Clamp01(Vector3.Dot(p-a,d)/Mathf.Max(.001f,d.sqrMagnitude));
                    if((p-(a+d*f)).sqrMagnitude<35)return true;}
            return false;
        }
        void DropTube(Transform t){if(t==null)return;t.gameObject.SetActive(false);
            var f=t.GetComponent<MeshFilter>();if(f&&f.sharedMesh)Object.Destroy(f.sharedMesh);Object.Destroy(t.gameObject);}
        void ClearMetroTube(){foreach(var b in tunnelBlocks.Values)DropTube(b);tunnelBlocks.Clear();}

        Transform BuildTubeBlock(Vector2Int k,List<int> list){
            var n=Metro;var nodes=n.Nodes;var origin=new Vector3((k.x+.5f)*TubeBlock,0,(k.y+.5f)*TubeBlock);
            var node=IndustrialArt.Group(root,"Перегон метро · "+k,origin);
            var verts=new List<Vector3>();var idx=new List<int>();var colors=new List<Color>();
            var solid=new List<int>();
            Color slab=new Color(.36f,.38f,.34f), foot=new Color(.26f,.26f,.23f), rust=new Color(.42f,.31f,.23f);
            Color iron=new Color(.53f,.52f,.45f),dirty=new Color(.25f,.28f,.26f),warn=new Color(.78f,.61f,.29f);
            void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tint,Vector3 normal,bool collides=false){
                int j=verts.Count;verts.Add(a-origin);verts.Add(b-origin);verts.Add(c-origin);verts.Add(d-origin);
                for(int l=0;l<4;l++)colors.Add(tint);
                bool up=Vector3.Dot(Vector3.Cross(b-a,c-a),normal)>=0;
                var buf=up?new[]{j,j+1,j+2,j,j+2,j+3}:new[]{j,j+2,j+1,j,j+3,j+2};
                idx.AddRange(buf);if(collides)solid.AddRange(buf);
            }
            Vector3 Side(int i){
                int m=nodes.Length-1;int l=i==0||i==m?m-1:i-1,r=i==m?1:i+1;
                Vector3 v=(nodes[i]-nodes[l]).normalized+(nodes[r]-nodes[i]).normalized;
                return new Vector3(v.z,0,-v.x).normalized;
            }
            foreach(int i in list){
                Vector3 a=nodes[i-1],b=nodes[i],ra=Side(i-1),rb=Side(i);
                Vector3 up=Vector3.up;
                Vector3 P(float f,float x,float y)=>Vector3.Lerp(a,b,f)+Vector3.Lerp(ra,rb,f)*x+up*y;
                void Strip(float x,float y,float x2,float y2,Color col,Vector3 face,bool walk=false,float start=0,float end=1){
                    Q(P(start,x,y),P(end,x,y),P(end,x2,y2),P(start,x2,y2),col,face,walk);}
                Strip(-3.41f,0,3.41f,0,foot,up,true);
                for(int sign=-1;sign<=1;sign+=2){
                    Vector3 toward=-sign*(ra+rb);
                    Strip(sign*3.4f,0,sign*3.4f,2.1f,slab,toward,true);
                    Strip(sign*3.4f,2.1f,sign*2.85f,3.48f,slab,toward-up,true);
                    Strip(sign*2.85f,3.48f,sign*1.52f,4.27f,slab,toward-up,true);
                    Strip(sign*1.52f,4.27f,0,4.46f,slab,-up,true);
                    Strip(sign*3.37f,.85f,sign*3.37f,.91f,iron,toward);
                    Strip(sign*3.37f,1.08f,sign*3.37f,1.15f,dirty,toward);
                    Strip(sign*2.06f,.065f,sign*3.34f,.065f,dirty,up);
                    Strip(sign*2.08f,.072f,sign*2.14f,.072f,warn,up);
                    Strip(sign*.82f-.068f,.145f,sign*.82f+.068f,.145f,iron,up);
                    Strip(sign*.82f-.058f,.044f,sign*.82f-.058f,.144f,rust,-ra);
                    Strip(sign*.82f+.058f,.044f,sign*.82f+.058f,.144f,rust,ra);
                    Strip(sign*3.38f,0,sign*3.38f,2.10f,dirty,toward,false,0,.012f);
                    Strip(sign*3.38f,2.10f,sign*2.82f,3.46f,dirty,toward-up,false,0,.012f);
                    Strip(sign*2.82f,3.46f,sign*1.50f,4.24f,dirty,toward-up,false,0,.012f);
                }
                float len=Vector3.Distance(a,b);int ties=Mathf.Max(1,Mathf.RoundToInt(len/.88f));
                for(int z=0;z<ties;z++){float t=(z+.5f)/ties,sl=.12f/len;Strip(-1.32f,.043f,1.32f,.043f,rust,up,false,Mathf.Max(0,t-sl),Mathf.Min(1,t+sl));}
                // Dense V11 geometric nodes must not multiply every old per-node
                // light. Fixed physical chainage spacing, same mesh and fixtures;
                // old world geometry/dressing is untouched.
                bool fixture=n.V11GeometryValid?Mathf.FloorToInt(n.NodeChainage(i)/18f)!=Mathf.FloorToInt(n.NodeChainage(i-1)/18f):i%2==0;
                if(fixture){
                    var light=art.Lamp(node,P(.5f,2.69f,3.17f)-origin,new Color(.65f,.78f,.69f),13f,1.7f);
                    light.shadows=LightShadows.None;light.renderMode=LightRenderMode.Auto;
                    var lamp=art.Box(node,"Нишевый фонарь",P(.5f,2.79f,3.31f)-origin,new Vector3(.26f,.13f,.87f),art.White);
                    lamp.transform.rotation=Quaternion.LookRotation(b-a,up);
                }
            }
            var m=new Mesh{name="Непрерывная обделка и рельсы"};m.indexFormat=IndexFormat.UInt32;m.SetVertices(verts);m.SetTriangles(idx,0);m.SetColors(colors);m.RecalculateNormals();m.RecalculateBounds();
            var mf=node.gameObject.AddComponent<MeshFilter>();mf.sharedMesh=m;node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=art.Soil;
            var col=new Mesh{name="Пол и свод тоннеля"};col.indexFormat=IndexFormat.UInt32;col.SetVertices(verts);col.SetTriangles(solid,0);col.RecalculateBounds();
            node.gameObject.layer=8;node.gameObject.AddComponent<MeshCollider>().sharedMesh=col;node.gameObject.AddComponent<MetroCollisionMesh>().Shape=col;
            return node;
        }
    }
    internal sealed class MetroCollisionMesh:MonoBehaviour{internal Mesh Shape;void OnDestroy(){if(Shape)Destroy(Shape);}}
}