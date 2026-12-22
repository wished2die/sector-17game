using UnityEngine;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        // Called only when an ordinary move is blocked and no crossing is already being followed.
        // Return approach and far abutment rather than the center: this keeps squads on the actual deck.
        internal bool TryFactionCrossing(Vector2 from,Vector2 to,out Vector2 near,out Vector2 far){
            near=far=default;
            if(!IsSketch||Sketch.Water(from)<-10f)return false;
            float best=float.MaxValue;bool found=false;
            foreach(var c in Sketch.Crossings){
                if(c.broken||c.length<1||c.width<1)continue;
                float signedA=Vector2.Dot(from-c.p,c.dir),signedB=Vector2.Dot(to-c.p,c.dir);
                if(signedA*signedB>=0f)continue;
                float half=c.length*.5f+2.6f;
                Vector2 arm=c.dir*(signedA<0?-half:half),a=c.p+arm,b=c.p-arm;
                float first=(from-a).magnitude;
                if(first>1800f)continue;
                float route=first+c.length+(b-to).magnitude;
                if(route>=best||!FactionStepAllowed(a)||!FactionStepAllowed(b))continue;
                near=a;far=b;best=route;found=true;
            }
            return found;
        }
    }
}