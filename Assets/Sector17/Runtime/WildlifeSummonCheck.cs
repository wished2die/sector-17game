using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        bool QaSummonFlier(string token)
        {
            SubmitSummonCheck("despawn animals");var player=PlayerPosition;var oldYaw=yaw;Transform live=null;string answer="";
            for(int i=0;i<4 && !live;i++)
            {
                Teleport(player,oldYaw+90f*i);answer=SubmitSummonCheck("summon "+token);live=SummonedAmbientActor(token);
            }
            bool valid=live && live.GetComponentInChildren<Renderer>() && SummonedAmbientCount==1 &&
                Vector2.Distance(FlatPoint(live.position),FlatPoint(player))<58 && world.SummonedLandCount==0;
            if(valid)
            {
                SubmitSummonCheck("summon "+token);
                valid=SummonedAmbientCount==1 && SummonedAmbientActor(token)==live;
                if(token=="butterfly"||token=="sandpiper")FaunaFieldPhoto(live,FaunaPhotoBounds(live),"summoned-"+token);
            }
            if(!valid)Debug.Log("Sector 17 flying summon QA "+token+": "+answer);
            SubmitSummonCheck("despawn animals");
            Check(valid && !SummonedAmbientActor(token) && SummonedAmbientCount==0,FaunaProof+"summon "+token+" creates the real nearby flyer, reuses it on repeat and removes it on command");
            Teleport(player,oldYaw);return valid;
        }

        IEnumerator VerifyWildlifeSummons()
        {
            var origin=world.Base;TransportAt(origin);clock=ShiftLength*.35f;AmbientWildlifeTick(.12f);
            QaSummonFlier("raven");QaSummonFlier("magpie");
            string[] tokens={"roe","deer","boar","wolf","fox","hare","sheep","pig","cow","goat","chicken","ram","rooster","hen"};
            var species=new[]{WildlifeSpecies.RoeDeer,WildlifeSpecies.RedDeer,WildlifeSpecies.Boar,WildlifeSpecies.Wolf,WildlifeSpecies.Fox,WildlifeSpecies.Hare,WildlifeSpecies.Sheep,WildlifeSpecies.Pig,WildlifeSpecies.Cow,WildlifeSpecies.Goat,WildlifeSpecies.Chicken,WildlifeSpecies.Sheep,WildlifeSpecies.Chicken,WildlifeSpecies.Chicken};
            var ordinary=new List<WildlifeAnimal>();
            foreach(var a in world.LandFauna)if(!a.Summoned&&a.Root)ordinary.Add(a);
            for(int i=0;i<tokens.Length;i++)
            {
                SubmitSummonCheck("despawn animals");var token=tokens[i];var answer=SubmitSummonCheck("summon "+token);
                WildlifeAnimal created=null;foreach(var n in world.LandFauna)if(n.Summoned&&n.Species==species[i])created=n;
                bool valid=created!=null&&created.Root && created.Root.GetComponentInChildren<Renderer>()!=null&&
                    Vector2.Distance(FlatPoint(created.Root.position),FlatPoint(PlayerPosition))<=17f && world.SummonedLandCount==1;
                if(valid&&(token=="ram"||token=="rooster"))valid=created.Morph==0;
                if(valid&&token=="hen")valid=created.Morph>0;
                if(!valid)Debug.Log("Sector 17 summon QA "+token+": "+answer);
                Check(valid,FaunaProof+"submitted console command summon "+token+" creates the requested nearby rendered animal and variant");
                if(valid&&(token=="ram"||token=="hen"||token=="cow"||token=="goat"||token=="boar"))
                    FaunaFieldPhoto(created.Root,FaunaPhotoBounds(created.Root),"summoned-"+token);
            }
            SubmitSummonCheck("despawn animals");SubmitSummonCheck("summon nothing");SubmitSummonCheck("summon goat typo");
            Check(world.SummonedLandCount==0,FaunaProof+"invalid species or trailing arguments do not create an animal");
            SubmitSummonCheck("summon корова");var ru=world.LastSummonedAnimal;Check(ru!=null && ru.Summoned && ru.Species==WildlifeSpecies.Cow,FaunaProof+"Russian animal alias summons the matching cow");SubmitSummonCheck("despawn animals");
            int frame=Time.frameCount+40;Open(Panel.Console);int before=world.SummonedLandCount;
            bool completes=ConsoleCompleted("summon go","summon goat",ref frame)&&ConsoleCompleted("summon butt","summon butterfly",ref frame)
                &&ConsoleCompleted("despawn ani","despawn animals",ref frame);
            ResetConsoleCompletion();consoleInput="summon ";int ct=consoleInput.Length;
            bool cycle=ConsoleCompletionTab(ct,ct,++frame,out ct)&&consoleInput.Trim()=="summon car"&&
                ConsoleCompletionTab(ct,ct,++frame,out ct)&&consoleInput.Trim()!="summon car"&&consoleInput.StartsWith("summon ");
            Check(completes&&cycle&&panel==Panel.Console&&world.SummonedLandCount==before,FaunaProof+"Tab cycles vehicle/animal targets and completes goat, butterfly and cleanup without execution");
            Open(null);
            SubmitSummonCheck("summon car");var kept=world.LastSummonedCar;int cars=world.SummonedCarCount;
            WildlifeAnimal oldest=null;for(int i=0;i<13;i++){pawn.rotation=Quaternion.Euler(0,29*i,0);SubmitSummonCheck("summon hare");if(i==0)oldest=world.LastSummonedAnimal;}
            int max=world.SummonedLandCount;SubmitSummonCheck("summon wolf");
            bool replaced=oldest!=null;foreach(var n in world.LandFauna)if(n==oldest)replaced=false;
            Check(replaced && max==8 && world.SummonedLandCount==max,FaunaProof+"over the eight-animal cap a new summon replaces the oldest temporary animal");
            SubmitSummonCheck("despawn animals");bool preserved=cars>0&&world.SummonedCarCount==cars&&world.LastSummonedCar==kept;
            foreach(var old in ordinary)if(old.Root && !old.Root.gameObject.activeInHierarchy)preserved=false;
            Check(world.SummonedLandCount==0&&preserved,FaunaProof+"despawn animals keeps the summoned vehicle and natural animal groups");
            SubmitSummonCheck("despawn cars");
            MoveTo(Location.Factory,"qa/summon-factory");SubmitSummonCheck("summon wolf");
            Check(Indoor && world.SummonedLandCount==0,FaunaProof+"an indoor summon is refused without teleportation");Leave();TransportAt(origin);
            SubmitSummonCheck("summon ram");SubmitSummonCheck("summon raven");bool had=world.SummonedLandCount==1 && SummonedAmbientCount==1;
            bool reopened=WriteCurrentCheckpoint()&&SelectFixtureWorld(1);Open(null);
            Check(had && reopened && world.SummonedLandCount==0 && SummonedAmbientCount==0,FaunaProof+"summoned land and flying animals do not reappear after saving and reopening the slot");
            yield return null;
        }
    }
}