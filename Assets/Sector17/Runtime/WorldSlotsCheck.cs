using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        static ExpeditionSave SlotFixtureSave(int seed,int wood)
        {
            var save=new ExpeditionSave{seed=seed,role=AntiMemory,secured=wood+15,points=4,
                mapVersion=0,terrainVersion=0,skills=new bool[Skills.Length],dFace=1,dSkin=2,dHair=3};
            save.pack[Supplies.Wood]=wood;
            return save;
        }

        bool SelectFixtureWorld(int id)
        {
            if(started)BackToTitle();
            OpenWorldSlots();
            return SelectWorldSlot(id);
        }

        IEnumerator VerifyWorldSlots()
        {
            const string tag="world slots: ";
            const int legacySeed=7130861,sameSeed=7130862;
            if(!SaveDisk.TestMode){Check(false,tag+"diagnostics never access the user's save directory");yield break;}
            string beforeDirectory=SaveDisk.SlotTestDirectory;
            var oldTitle=titleWorldSlots;
            string oldStatus=worldSlotsStatus;
            string directory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","WorldSlots-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            SaveDisk.SlotTestDirectory=directory;
            try
            {
                if(started)BackToTitle();
                string oldSingle=Path.Combine(directory,"expedition-"+legacySeed+".json");
                string oldBytes=JsonUtility.ToJson(SlotFixtureSave(legacySeed,11),true);
                File.WriteAllText(oldSingle,oldBytes);
                OpenWorldSlots();
                var table=SaveDisk.WorldSlots();
                var imported=SaveDisk.ReadSlot(1);
                Check(SaveDisk.SlotCount==5 && table.Length==5 && imported.Occupied && imported.Imported &&
                    imported.State.seed==legacySeed && imported.State.pack[Supplies.Wood]==11 && imported.State.mapVersion==0 &&
                    File.ReadAllText(oldSingle)==oldBytes,
                    tag+"the old flat save is imported into slot one without writing or deleting the source file");
                bool legacyOpened=SelectWorldSlot(1);
                Check(legacyOpened && started && activeWorldSlot==1 && activeWorldKey==imported.Key &&
                    state.seed==legacySeed && state.pack[Supplies.Wood]==11 && state.mapVersion==0,
                    tag+"the world selector really loads the imported legacy level and its existing stock");

                bool openedIntake=SelectFixtureWorld(2);
                Check(openedIntake && panel==Panel.Intake && !started,tag+"choosing a free slot enters normal character intake before creating the world");
                if(!openedIntake || panel!=Panel.Intake)yield break;
                CreateWorldInSlot(2,sameSeed);
                var two=SaveDisk.ReadSlot(2);
                bool uiCreate=started && activeWorldSlot==2 && two.Occupied && two.Key==activeWorldKey &&
                    two.State.seed==sameSeed;
                Check(uiCreate,tag+"the selected empty slot gets a real world from the production intake flow");
                if(!uiCreate)yield break;

                bool third=SaveDisk.CreateSlot(3,SlotFixtureSave(sameSeed,73));
                var three=SaveDisk.ReadSlot(3);
                Check(third && three.Occupied && three.Key!=two.Key && three.State.seed==sameSeed &&
                    three.State.pack[Supplies.Wood]==73,tag+"two worlds can share a seed without sharing a slot, key or inventory");

                string goodPrimary=Path.Combine(directory,"world-slots-v1","slot-03","checkpoint.json");
                string goodBytes=File.ReadAllText(goodPrimary);
                var invalidCheckpoint=SlotFixtureSave(sameSeed,99);invalidCheckpoint.version=0;
                bool wroteInvalid=SaveDisk.WriteSlot(3,three.Key,invalidCheckpoint);
                var afterInvalid=SaveDisk.ReadSlot(3);
                Check(!wroteInvalid && File.ReadAllText(goodPrimary)==goodBytes && afterInvalid.State!=null &&
                    afterInvalid.State.pack[Supplies.Wood]==73,tag+"invalid staged checkpoint cannot replace the last valid slot primary");

                string back=goodPrimary+".bak";
                Check(SaveDisk.WriteSlot(3,three.Key,SlotFixtureSave(sameSeed,73))&&File.Exists(back),
                    tag+"valid update creates a recoverable previous primary");
                if(!File.Exists(back))yield break;
                string backupBytes=File.ReadAllText(back),primaryBytes=File.ReadAllText(goodPrimary);
                Check(!SaveDisk.WriteSlot(3,three.Key,SlotFixtureSave(sameSeed+1,99))&&
                    File.ReadAllText(back)==backupBytes&&File.ReadAllText(goodPrimary)==primaryBytes,
                    tag+"a valid current primary with a different seed cannot be overwritten");
                File.WriteAllText(goodPrimary,JsonUtility.ToJson(SlotFixtureSave(0,37)));
                var zero=SaveDisk.ReadSlot(3);
                Check(zero.State?.seed==0&&zero.State.pack[Supplies.Wood]==37,
                    tag+"explicit seed zero opens its own checkpoint");
                // A missing root seed must not turn a damaged world into seed zero.
                string missingSeed=primaryBytes.Replace("\"seed\"","\"lostSeed\"");
                File.WriteAllText(goodPrimary,missingSeed);
                var recovered=SaveDisk.ReadSlot(3);
                Check(missingSeed!=primaryBytes&&recovered.State?.seed==sameSeed&&
                    recovered.State.pack[Supplies.Wood]==73&&File.ReadAllText(back)==backupBytes,
                    tag+"missing seed falls back to original world, actual="+recovered.State?.seed);
                Check(!SaveDisk.WriteSlot(3,three.Key,SlotFixtureSave(0,99))&&
                    File.ReadAllText(goodPrimary)==missingSeed&&File.ReadAllText(back)==backupBytes,
                    tag+"missing seed cannot authorize replacing the original world with seed zero");
                Check(SaveDisk.WriteSlot(3,three.Key,SlotFixtureSave(sameSeed,73))&&
                    File.ReadAllText(back)==backupBytes&&SaveDisk.ReadSlot(3).State?.seed==sameSeed,
                    tag+"missing seed allows recovery without rotating a corrupt primary into backup");
                File.WriteAllText(goodPrimary,"{}"); // only the isolated temporary QA slot
                Check(SaveDisk.ReadSlot(3).State?.pack[Supplies.Wood]==73,
                    tag+"corrupt primary still loads the proven backup");
                var corruptStage=SlotFixtureSave(sameSeed,99);corruptStage.version=0;
                Check(!SaveDisk.WriteSlot(3,three.Key,corruptStage)&&File.ReadAllText(back)==backupBytes&&File.ReadAllText(goodPrimary)=="{}",
                    tag+"invalid stage leaves both a damaged primary and good backup untouched");
                Check(SaveDisk.WriteSlot(3,three.Key,SlotFixtureSave(sameSeed,73))&&
                    SaveDisk.ReadSlot(3).State?.pack[Supplies.Wood]==73&&File.ReadAllText(back)==backupBytes,
                    tag+"repair with valid new primary preserves exact last good backup");
                if(SystemInfo.operatingSystemFamily==OperatingSystemFamily.Windows){
                    bool denied;
                    using(var busy=new FileStream(goodPrimary,FileMode.Open,FileAccess.Read,FileShare.None))
                        denied=!SaveDisk.WriteSlot(3,three.Key,SlotFixtureSave(sameSeed,99));
                    Check(denied&&SaveDisk.ReadSlot(3).State?.pack[Supplies.Wood]==73&&File.ReadAllText(back)==backupBytes,
                        tag+"locked destination refuses save and leaves both checkpoints unchanged");
                }
                Check(Directory.GetFiles(Path.GetDirectoryName(goodPrimary),"checkpoint.json.tmp-*").Length==0,
                    tag+"all failed staging files are removed");

                // Call the production periodic-save path using only the isolated
                // fixture. No live user save directory and no real pause/wait needed.
                string activePrimary=Path.Combine(directory,"world-slots-v1","slot-02","checkpoint.json");
                string activeBytes=File.ReadAllText(activePrimary),realKey=activeWorldKey;
                bool wasVerifying=verifying,wasGuest=lanGuestWorld;
                float retryBefore=survivalSaveAt,noticeBefore=survivalSaveNoticeAt;
                try{
                    verifying=false;lanGuestWorld=false;
                    activeWorldKey=Guid.NewGuid().ToString("N");
                    survivalSaveAt=Time.unscaledTime-1f;survivalSaveNoticeAt=0f;
                    TickContinuousSurvival();
                    Check(notice.Contains("Не удалось автоматически сохранить мир")&&
                        Mathf.Abs(survivalSaveAt-Time.unscaledTime-SurvivalAutosaveRetry)<.2f&&
                        File.ReadAllText(activePrimary)==activeBytes,
                        tag+"failed real auto-save reports failure, retries in 10 seconds, and changes no checkpoint");
                    notice="QA not repeated";
                    survivalSaveAt=Time.unscaledTime-1f;TickContinuousSurvival();
                    Check(notice=="QA not repeated"&&File.ReadAllText(activePrimary)==activeBytes,
                        tag+"repeated write failure is rate-limited without suppressing retries");
                    activeWorldKey=realKey;lanGuestWorld=true;
                    survivalSaveAt=Time.unscaledTime-1f;float guestDue=survivalSaveAt;
                    TickContinuousSurvival();
                    Check(!WriteCurrentCheckpoint()&&survivalSaveAt==guestDue&&File.ReadAllText(activePrimary)==activeBytes,
                        tag+"guest may not checkpoint or turn the periodic writer into a host writer");
                    lanGuestWorld=false;survivalSaveAt=Time.unscaledTime-1f;
                    TickContinuousSurvival();
                    Check(Mathf.Abs(survivalSaveAt-Time.unscaledTime-SurvivalAutosaveInterval)<.2f&&
                        survivalSaveNoticeAt==0f&&SaveDisk.ReadSlot(2).State!=null,
                        tag+"after write authority recovers, real auto-save succeeds and normal interval is restored");
                }finally{
                    activeWorldKey=realKey;verifying=wasVerifying;lanGuestWorld=wasGuest;
                    survivalSaveAt=retryBefore;survivalSaveNoticeAt=noticeBefore;
                }

                BackToTitle();
                OpenWorldSlots();
                noticeUntil=0;
                yield return CaptureFrame("world-slots");

                bool fourth=SaveDisk.CreateSlot(4,SlotFixtureSave(sameSeed+1,19));
                bool fifth=SaveDisk.CreateSlot(5,SlotFixtureSave(sameSeed+2,29));
                bool sixth=SaveDisk.CreateSlot(6,SlotFixtureSave(sameSeed+3,99));
                bool occupied=SaveDisk.CreateSlot(3,SlotFixtureSave(sameSeed+9,99));
                bool badKey=SaveDisk.WriteSlot(3,two.Key,SlotFixtureSave(sameSeed,99));
                var full=SaveDisk.WorldSlots();
                Check(fourth && fifth && !sixth && !occupied && !badKey && full.Length==5 &&
                    Array.TrueForAll(full,row=>row.Occupied) && SaveDisk.ReadSlot(3).State.pack[Supplies.Wood]==73 &&
                    SaveDisk.ReadSlot(6).State==null && !Directory.Exists(Path.Combine(directory,"world-slots-v1","slot-06")),
                    tag+"five worlds are accepted; a sixth, an occupied slot and another slot's write key are all refused");

                bool secondSelected=SelectFixtureWorld(2);
                if(secondSelected && started && activeWorldSlot==2)
                {
                    state.pack[Supplies.Wood]=37;
                    collected.Add("qa/slot-two-only");
                    Dispatch();
                }
                var changed=SaveDisk.ReadSlot(2);
                var bystander=SaveDisk.ReadSlot(3);
                Check(secondSelected && changed.Occupied && bystander.Occupied &&
                    changed.State.pack[Supplies.Wood]==37 && changed.State.found.Contains("qa/slot-two-only") &&
                    bystander.State.pack[Supplies.Wood]==73 && !bystander.State.found.Contains("qa/slot-two-only"),
                    tag+"saving progress through the real checkpoint updates only the selected same-seed world");
                bool thirdSelected=SelectFixtureWorld(3);
                Check(thirdSelected && started && activeWorldSlot==3 && state.seed==sameSeed &&
                    state.pack[Supplies.Wood]==73 && !collected.Contains("qa/slot-two-only"),
                    tag+"choosing the other same-seed world really swaps the running expedition and collection state");

                if(started)BackToTitle();
                yield return CaptureFrame("menu-with-saves");
                bool reopened=SelectFixtureWorld(2);
                Check(reopened && started && activeWorldSlot==2 && state.pack[Supplies.Wood]==37,
                    tag+"the Worlds menu still opens the chosen valid checkpoint after returning to the main menu");
                if(started)BackToTitle();
                OpenWorldSlots();

                var oldFive=SaveDisk.ReadSlot(5);
                RequestWorldArchive(5);
                Check(oldFive.Occupied && SaveDisk.ReadSlot(5).Occupied && SaveDisk.ReadSlot(4).Occupied,
                    tag+"asking to remove a world does not alter any slot before explicit confirmation");
                OpenWorldSlots();
                bool afterCancel=ConfirmWorldArchive();
                Check(!afterCancel && SaveDisk.ReadSlot(5).Occupied,
                    tag+"cancelling removal cannot archive the selected world");
                RequestWorldArchive(5);
                bool archived=ConfirmWorldArchive();
                bool isolated=archived && !SaveDisk.ReadSlot(5).Occupied && SaveDisk.ReadSlot(4).Occupied;
                bool keptBackup=Array.Exists(Directory.GetFiles(directory,"*.json",SearchOption.AllDirectories),
                    path=>File.ReadAllText(path).Contains("\"seed\": "+(sameSeed+2)) ||
                          File.ReadAllText(path).Contains("\"seed\":"+(sameSeed+2)));
                Check(isolated && keptBackup,tag+"explicit confirmation releases only that slot but keeps a recoverable archived copy");
                bool reuse=SaveDisk.CreateSlot(5,SlotFixtureSave(sameSeed+5,57));
                var reused=SaveDisk.ReadSlot(5);
                Check(reuse && reused.Occupied && reused.Key!=oldFive.Key &&
                    !SaveDisk.WriteSlot(5,oldFive.Key,SlotFixtureSave(sameSeed+5,99)) &&
                    !SaveDisk.ArchiveSlot(5,oldFive.Key) && SaveDisk.ReadSlot(5).State.pack[Supplies.Wood]==57 &&
                    File.ReadAllText(oldSingle)==oldBytes,
                    tag+"a reused slot cannot be erased or overwritten via stale keys, and the original saved file is still intact");
            }
            finally
            {
                if(started)BackToTitle();
                SaveDisk.SlotTestDirectory=beforeDirectory;
                titleWorldSlots=oldTitle;
                worldSlotsStatus=oldStatus;
                Open(Panel.Main);
            }
        }
    }
}
