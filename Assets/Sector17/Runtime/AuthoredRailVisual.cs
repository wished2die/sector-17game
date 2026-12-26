using System.Collections.Generic;
using UnityEngine;
namespace Sector17
{
    /// <summary>Only delivered mesh/material/LOD hierarchy and named physical car landmarks. Dispatcher owns velocity/collision.</summary>
    public sealed class AuthoredRailVisual:MonoBehaviour
    {
        [SerializeField] Bounds bodyBounds;
        [SerializeField] Vector3 seatEye,positiveDoor,negativeDoor;
        [SerializeField] LODGroup lodGroup;
        [SerializeField] Transform[] doorLeaves;
        [SerializeField] int[] doorSides;
        [SerializeField] float[] doorTravel;
        Vector3[] rest;
        int targetSide,slidingSide;
        float doorOpen;
        public Bounds BodyBounds=>bodyBounds;
        public Vector3 SeatEye=>seatEye;
        public Vector3 DoorPoint(int side)=>side<0?negativeDoor:positiveDoor;
        public bool Valid=>lodGroup&&lodGroup.lodCount==3&&bodyBounds.size.z>5;
        public void Configure(Bounds box,Vector3 seat,Vector3 plus,Vector3 minus,LODGroup group,Transform[] leaves,int[] sides,float[] travel)
        {bodyBounds=box;seatEye=seat;positiveDoor=plus;negativeDoor=minus;lodGroup=group;doorLeaves=leaves;doorSides=sides;doorTravel=travel;}
        void Awake()
        {
            if(doorLeaves==null)return;rest=new Vector3[doorLeaves.Length];
            for(int i=0;i<rest.Length;i++)if(doorLeaves[i])rest[i]=doorLeaves[i].localPosition;
        }
        public void Show(bool value){if(gameObject.activeSelf!=value)gameObject.SetActive(value);}
        public void Doors(int side)
        {
            if(side==targetSide)return;
            targetSide=side;
            if(side!=0){
                // A stop/side change can be delivered while this remote coach is hidden.
                // Close the previous side immediately; don't wait for an Update that may never run.
                if(slidingSide!=side){doorOpen=0;slidingSide=side;ApplyDoorPose();}
                if(lodGroup)lodGroup.ForceLOD(0);
            }else if(doorOpen<=0f){
                ApplyDoorPose();
                if(lodGroup)lodGroup.ForceLOD(-1);
            }
        }
        void ApplyDoorPose()
        {
            if(rest==null||doorLeaves==null||doorSides==null||doorTravel==null)return;
            for(int i=0;i<rest.Length&&i<doorLeaves.Length&&i<doorSides.Length&&i<doorTravel.Length;i++)if(doorLeaves[i])
            {
                var leaf=doorLeaves[i];float f=doorSides[i]==slidingSide?doorOpen:0;
                leaf.localPosition=rest[i]+leaf.parent.InverseTransformVector(transform.TransformVector(Vector3.forward*doorTravel[i]*f));
            }
        }
        void Update()
        {
            if(rest==null)return;
            float old=doorOpen;doorOpen=Mathf.MoveTowards(doorOpen,targetSide==0?0:1,Time.deltaTime*1.85f);
            if(old==doorOpen&&targetSide==0&&old==0)return;
            ApplyDoorPose();
            if(targetSide==0&&doorOpen<=0f&&lodGroup)lodGroup.ForceLOD(-1);
        }
        static readonly string[] RequiredTypes={"Diesel","Workcart","Flatbed","Tanker","Subway"};
        public static bool BankReady()
        {
            foreach(var type in RequiredTypes){var asset=Load(type);if(!asset||!asset.Valid)return false;}
            return true;
        }
        public static AuthoredRailVisual Load(string type)
        {var obj=Resources.Load<GameObject>("Sector17/Rail/"+type);return obj?obj.GetComponent<AuthoredRailVisual>():null;}
        // Battery ceiling fittings travel with this passenger coach. Downward cones and a short
        // fade distance keep their cost and spill local; no light is ever attached to the eye.
        internal int PassengerFixtureCount {get;private set;}
        void FitPassengerLighting()
        {
            if(doorLeaves==null||doorLeaves.Length!=16||PassengerFixtureCount!=0)return;
            for(int i=-1;i<=1;i++)
            {
                var fitting=new GameObject("Passenger ceiling luminaire "+(i+2));
                fitting.transform.SetParent(transform,false);
                fitting.transform.localPosition=new Vector3(0,3.18f,i*5.25f);
                fitting.transform.localRotation=Quaternion.Euler(90f,0f,0f);
                var light=fitting.AddComponent<Light>();
                light.type=LightType.Spot;
                var hd=HdrpWorldLighting.InitPunctual(light);
                light.lightUnit=UnityEngine.Rendering.LightUnit.Lumen;
                light.intensity=1450f;light.range=6.6f;light.spotAngle=132f;light.innerSpotAngle=76f;
                light.useColorTemperature=false;light.color=new Color32(238,237,222,255);
                light.shadows=LightShadows.None;hd.volumetricDimmer=.08f;hd.fadeDistance=38f;
                PassengerFixtureCount++;
            }
        }
        public static AuthoredRailVisual Mount(AuthoredRailVisual asset,Transform root,float gaugeScale)
        {
            if(!asset||!asset.Valid)return null;
            var instance=Instantiate(asset,root,false);
            instance.transform.localScale=new Vector3(gaugeScale,1,1);
            instance.FitPassengerLighting();
            // Real colliders remain owned by dispatcher. A visual prefab is never a second physics actor.
            foreach(var c in instance.GetComponentsInChildren<Collider>(true))c.enabled=false;
            return instance;
        }
    }
}
