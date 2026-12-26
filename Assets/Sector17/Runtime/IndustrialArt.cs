using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();
        readonly Mesh casting, taper, oval;
        internal readonly Mesh Gable;
        internal readonly Material Concrete, Metal, Beam, Amber, Red, Green, White, Rubber, Timber, Pine, Soil;
        static Font font;
        static Material lettering;
        internal static Font Font => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        internal IndustrialArt()
        {
            Concrete = Paint("#908D85", .78f, 0, Stock.Masonry);
            Metal = Paint("#53616A", .7f);
            Beam = Paint("#343337", .63f);
            Amber = Paint("#E6A332", .56f);
            Red = Paint("#FF754C", .1f, 1.1f);
            Green = Paint("#8FDBAB", .08f, 1.15f);
            White = Paint("#E2E9C8", .08f, .72f);
            Rubber = Paint("#242628", .42f, 0, Stock.Rubber);
            Timber = Paint("#69513D", .6f, 0, Stock.Timber);
            Pine = Paint("#42574A", .44f);
            Soil = Paint("#FFFFFF", .64f, 0, Stock.Field);
            if (Soil.HasProperty("_TintByVertex")) Soil.SetFloat("_TintByVertex", 1);
            RoadFinish();
            casting = Lathe("Литой профиль", 12, new[] { -.5f,-.46f,-.395f,.395f,.46f,.5f },
                new[] { .34f,.452f,.5f,.5f,.452f,.34f });
            taper = Lathe("Конус", 12, new[] { -.5f,-.455f,-.38f,.06f,.5f }, new[] { .34f,.47f,.51f,.31f,.012f });
            oval = Lathe("Сферический корпус", 16, new[] { -.5f,-.468f,-.376f,-.235f,-.08f,.08f,.235f,.376f,.468f,.5f },
                new[] { .075f,.19f,.34f,.44f,.495f,.495f,.44f,.34f,.19f,.075f });
            Chest = Lathe("Торс",16,new[]{-.5f,-.41f,-.16f,.12f,.29f,.38f,.5f},
                new[]{.33f,.36f,.42f,.50f,.53f,.47f,.22f});
            Calf = Lathe("Анатомический профиль",12,new[]{-.5f,-.44f,-.32f,-.09f,.19f,.33f,.43f,.5f},
                new[]{.26f,.34f,.33f,.41f,.51f,.49f,.41f,.29f});
            lettering = new Material(Resources.Load<Shader>("Sector17/Lettering"));
            Gable = GableProfile();
            RefreshFont(Font);
            Font.textureRebuilt += RefreshFont;
        }

        static void RefreshFont(Font updated)
        {
            if (updated == font && lettering != null) lettering.mainTexture = font.material.mainTexture;
        }

        internal Material Paint(string hex, float wear = .43f, float glow = 0, Stock stock = Stock.Steel)
        {
            string key = hex + "/" + wear + "/" + glow + "/" + (int)stock;
            if (palette.TryGetValue(key, out var existing)) return existing;
            ColorUtility.TryParseHtmlString(hex, out var color);
            var material = CreatePortStock(hex, color, wear, glow, stock);
            palette.Add(key, material);
            return material;
        }

        internal void Dispose()
        {
            DisposeLegacySitePanelMeshes();
            foreach (var material in palette.Values) Object.Destroy(material);
            if(portalFittings!=null) Object.Destroy(portalFittings);
            if(caseFittings!=null) Object.Destroy(caseFittings);
            foreach(var hardware in fittings) if(hardware!=null) Object.Destroy(hardware);
            Object.Destroy(stockMask);
            if(Asphalt!=null)Object.Destroy(Asphalt);
            Object.Destroy(casting);
            Object.Destroy(Chest);
            Object.Destroy(Calf);
            if(bogMantle!=null) Object.Destroy(bogMantle);
            foreach(var mesh in bevels.Values) Object.Destroy(mesh);
            foreach(var tree in trees) if(tree!=null) Object.Destroy(tree);
            if(boughs!=null) Object.Destroy(boughs);
            if(vistaBoughs!=null) Object.Destroy(vistaBoughs);
            foreach(var proxy in canopyProxies) if(proxy!=null) Object.Destroy(proxy);
            foreach(var bark in barkCollisions) if(bark!=null) Object.Destroy(bark);
            foreach(var mesh in new[]{pennant,rose,gantry,drain}) if(mesh!=null) Object.Destroy(mesh);
            foreach(var mesh in new[]{cage,chain,rib}) if(mesh!=null) Object.Destroy(mesh);
            Object.Destroy(oval);
            Object.Destroy(taper);
            Object.Destroy(Gable);
            Font.textureRebuilt -= RefreshFont;
            Object.Destroy(lettering);
        }

        internal static Transform Group(Transform parent, string name, Vector3 position)
        {
            var groupName=StructureNames.ForGroup(name);
            var result = new GameObject(groupName).transform;
            result.SetParent(parent, false);
            result.localPosition = position;
            if(groupName!=null && groupName.StartsWith(StructureNames.Prefix,System.StringComparison.Ordinal)){
                result.gameObject.AddComponent<RtSpawnMarker>();
                var tracker=parent?parent.GetComponentInParent<RtTrackingRoot>(true):null;
                if(tracker!=null)tracker.World?.SawRt(result);
            }
            return result;
        }

        internal GameObject Box(Transform parent, string name, Vector3 position, Vector3 size,
            Material material, bool solid = false)
        {
            var item = GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            item.transform.localScale = size;
            item.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (size.x>.035f && size.y>.035f && size.z>.035f &&
                Mathf.Max(size.x,Mathf.Max(size.y,size.z)) < 3.3f)
                item.GetComponent<MeshFilter>().sharedMesh = CastBlock(size);
            if (solid) item.layer = 8;
            else item.GetComponent<Collider>().enabled = false;
            return item;
        }

        internal GameObject Facet(Transform parent, string name, Vector3 position, Vector3 size,
            Material material, bool solid = false, Mesh profile = null)
        {
            var item = Group(parent, name, position).gameObject;
            item.transform.localScale = size;
            item.AddComponent<MeshFilter>().sharedMesh = profile != null ? profile : casting;
            var renderer = item.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (solid)
            {
                var collider = item.AddComponent<CapsuleCollider>();
                collider.radius = .36f;
                collider.height = 1;
                item.layer = 8;
            }
            return item;
        }

        internal void Pipe(Transform parent, Vector3 from, Vector3 to, float diameter, Material material, bool solid=false)
        {
            var axis = to - from;
            if (axis.sqrMagnitude < .0001f) return;
            var pipe = Facet(parent, "Труба", (from + to) * .5f,
                new Vector3(diameter, axis.magnitude, diameter), material);
            pipe.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
            if(solid)
            {
                pipe.layer=8;
                pipe.AddComponent<BoxCollider>().size=Vector3.one;
            }
        }

        internal Light Lamp(Transform parent, Vector3 pos, Color color, float range, float intensity, bool shadow = false)
        {
            var light = Group(parent, "Светильник", pos).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            HdrpWorldLighting.InitPunctual(light); light.intensity = HdrpWorldLighting.Candela(intensity);
            light.shadows = shadow ? LightShadows.Hard : LightShadows.None;
            return light;
        }

        internal static TextMesh Sign(Transform parent, string label, Vector3 position, float size, Color color,
            float yaw = 0)
        {
            var node = Group(parent, "Табличка", position);
            node.localRotation = Quaternion.Euler(0, yaw, 0);
            var mesh = node.gameObject.AddComponent<TextMesh>();
            mesh.font = Font;
            var renderer=mesh.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=lettering;
            renderer.forceRenderingOff=true; // World labels are silent; interaction targets retain their own labels.
            mesh.text = label;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.fontSize = 68;
            mesh.characterSize = size * .59f;
            mesh.fontStyle = FontStyle.Bold;
            mesh.color = color;
            return mesh;
        }

        internal void Crate(Transform parent, Vector3 pos, bool interactable = false)
        {
            if(caseFittings==null) caseFittings=CastTrim(false);
            Facet(parent,"Полозья и петли",pos,Vector3.one,ForageStock(),false,caseFittings);
            Box(parent, "Корпус", pos + Vector3.up * .32f, new Vector3(1.05f, .64f, .69f), Beam, !interactable);
            Box(parent, "Крышка", pos + Vector3.up * .65f, new Vector3(1.14f, .13f, .75f), Metal);
            for (int i = -1; i <= 1; i += 2)
            {
                Box(parent, "Окантовка", pos + new Vector3(i * .38f, .36f, -.355f),
                    new Vector3(.085f, .63f, .025f), Amber);
                Box(parent,"Замок",pos+new Vector3(i*.38f,.577f,-.39f),new Vector3(.13f,.176f,.052f),Rubber);
                Box(parent,"Защёлка",pos+new Vector3(i*.38f,.58f,-.429f),new Vector3(.067f,.105f,.034f),Metal);
            }
            Box(parent,"Ручка",pos+new Vector3(0,.41f,-.383f),new Vector3(.28f,.071f,.10f),Metal);
        }

        internal void Portal(Transform parent, Vector3 pos, Material glow)
        {
            if(portalFittings==null) portalFittings=CastTrim(true);
            Facet(parent,"Арматура шлюза",pos,Vector3.one,ForageStock(),false,portalFittings);
            for (int i = -1; i <= 1; i += 2)
            {
                Facet(parent, "Опора", pos + new Vector3(i * 1.02f, 1.14f, 0), new Vector3(.42f, 2.28f, .48f), Beam, true);
                Box(parent, "Световая полоса", pos + new Vector3(i * .92f, 1.15f, -.23f),
                    new Vector3(.10f, 1.83f, .045f), glow);
                Pipe(parent,pos+new Vector3(i*1.21f,.01f,-.2f),pos+new Vector3(i*1.21f,2.38f,-.2f),.12f,Metal);
                for(int j=0;j<4;j++)
                    Box(parent,"Захват",pos+new Vector3(i*1.10f,.24f+j*.61f,-.215f),
                        new Vector3(.32f,.107f,.152f),j%3==0?Amber:Metal);
                Box(parent,"Сегмент рамы",pos+new Vector3(i*.91f,2.14f,-.20f),
                    new Vector3(.16f,.74f,.23f),Beam).transform.localRotation=Quaternion.Euler(0,0,i*46);
            }
            Box(parent, "Перемычка", pos + Vector3.up * 2.32f, new Vector3(2.42f, .32f, .52f), Beam, true);
            Box(parent, "Индикатор", pos + new Vector3(0, 2.29f, -.27f), new Vector3(.74f, .085f, .035f), glow);
        }

        static Mesh GableProfile()
        {
            var vertices = new List<Vector3>();
            var tris = new List<int>();
            Vector3 a = new Vector3(-.5f,0,-.5f), b = new Vector3(.5f,0,-.5f), c = new Vector3(0,1,-.5f);
            var d = Vector3.forward;
            AddTriangle(vertices,tris,a,c,b);
            AddTriangle(vertices,tris,a+d,b+d,c+d);
            AddTriangle(vertices,tris,a,b,a+d);
            AddTriangle(vertices,tris,a+d,b,b+d);
            var mesh = new Mesh { name = "Профиль фронтона" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(tris,0);
            mesh.RecalculateNormals();
            return mesh;
        }

        static Mesh Lathe(string name, int sides, float[] levels, float[] radii)
        {
            var points = new List<Vector3>();
            var indices = new List<int>();
            Vector3 Ring(int side, int row)
            {
                float angle = (side + .5f) * 2 * Mathf.PI / sides;
                return new Vector3(Mathf.Cos(angle) * radii[row], levels[row], Mathf.Sin(angle) * radii[row]);
            }
            for (int row = 0; row < levels.Length - 1; row++)
            for (int side = 0; side < sides; side++)
            {
                Vector3 a = Ring(side, row);
                Vector3 b = Ring(side + 1, row);
                Vector3 c = Ring(side, row + 1);
                Vector3 d = Ring(side + 1, row + 1);
                AddTriangle(points, indices, a, c, b);
                AddTriangle(points, indices, c, d, b);
            }
            for (int side = 0; side < sides; side++)
            {
                int last = levels.Length - 1;
                AddTriangle(points, indices, Vector3.down * .5f, Ring(side, 0), Ring(side + 1, 0));
                AddTriangle(points, indices, Vector3.up * .5f, Ring(side + 1, last), Ring(side, last));
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetUVs(2, new List<Vector2>(System.Array.ConvertAll(points.ToArray(), _ => Vector2.right)));
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            // Blend analytical profile normals with the facet planes. Keep the end caps sharp.
            var normals=mesh.normals;
            for(int row=0;row<levels.Length-1;row++)
            for(int corner=0;corner<sides*6;corner++)
            {
                int id=row*sides*6+corner;
                var p=points[id];
                int ring=p.y==levels[row] ? row : row+1;
                int lo=Mathf.Max(0,ring-1),hi=Mathf.Min(levels.Length-1,ring+1);
                var radial=new Vector3(p.x,0,p.z).normalized;
                var slope=radial*(levels[hi]-levels[lo])-Vector3.up*(radii[hi]-radii[lo]);
                float blend=levels.Length<=6 ? .34f : .74f;
                normals[id]=Vector3.Lerp(normals[id],slope.normalized,blend).normalized;
            }
            mesh.normals=normals;
            return mesh;
        }

        internal static void AddTriangle(List<Vector3> vertices, List<int> indices, Vector3 a, Vector3 b, Vector3 c)
        {
            int id = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            indices.Add(id);
            indices.Add(id + 1);
            indices.Add(id + 2);
        }
    }

    internal sealed partial class MonitorEffect : MonoBehaviour
    {
        internal const int StandardWidth=0,MaxWidth=2560;
        internal static int ResolvedWidth(int source,int selected)=>selected<=0?source:Mathf.Min(source,Mathf.Clamp(selected,300,MaxWidth));
        internal int Pixels=StandardWidth;
        internal float Blink,Stress,Vhs;
        internal bool Helmet,PackFocus,NightVision,HudHidden;
        bool edgeAA=true;
        internal bool EdgeAA {get=>edgeAA;set{edgeAA=value;ApplyAA();}}
        UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData hd;
        UnityEngine.Rendering.HighDefinition.CustomPassVolume visorVolume;
        SectorVisorPass visor;
        void Awake(){
            var cam=GetComponent<Camera>();
            hd=cam.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
            if(!hd)hd=cam.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
            cam.allowMSAA=false;cam.allowDynamicResolution=false;hd.allowDynamicResolution=false;hd.dithering=false;ApplyAA();
            visorVolume=gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.CustomPassVolume>();
            visorVolume.injectionPoint=UnityEngine.Rendering.HighDefinition.CustomPassInjectionPoint.AfterPostProcess;
            visorVolume.targetCamera=cam;
            visor=new SectorVisorPass{ owner=this, name="Sector 17 | Field visor",
                targetColorBuffer=UnityEngine.Rendering.HighDefinition.CustomPass.TargetBuffer.Camera,
                targetDepthBuffer=UnityEngine.Rendering.HighDefinition.CustomPass.TargetBuffer.None};
            visorVolume.customPasses.Add(visor);
        }
        void ApplyAA(){
            if(!hd)return;
            // Orthographic instrument panels need stable texel edges without temporal jitter.
            hd.antialiasing=!edgeAA?UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData.AntialiasingMode.None:
                GetComponent<Camera>().orthographic?UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing:
                UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            hd.TAAQuality=UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData.TAAQualityLevel.Medium;
            hd.taaSharpenStrength=.16f;
        }
        void OnEnable(){if(visorVolume)visorVolume.enabled=true;}
        void OnDisable(){if(visorVolume)visorVolume.enabled=false;}
        void OnDestroy(){if(visorVolume)Destroy(visorVolume);}
    }

    internal sealed class VhsScreenOverlay : MonoBehaviour
    {
        internal MonitorEffect monitor;
        Material material;
        void Awake(){
            var shader=Resources.Load<Shader>("Sector17/VhsScreen");
            if(shader && shader.isSupported)material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
        }
        void OnGUI(){
            if(Event.current.type!=EventType.Repaint || !monitor || monitor.HudHidden || monitor.Vhs<=0 || !material)return;
            GUI.depth=-10000;
            var matrix=GUI.matrix;
            GUI.matrix=Matrix4x4.identity;
            material.SetFloat("_Intensity",Mathf.Clamp01(monitor.Vhs));
            Graphics.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture,material);
            GUI.matrix=matrix;
        }
        void OnDestroy(){if(material)Destroy(material);}
    }
}
