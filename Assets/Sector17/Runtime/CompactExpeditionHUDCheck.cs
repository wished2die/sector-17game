using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyCompactExpeditionHUD()
        {
            const string proof="Compact Expedition HUD: ";
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
            Begin(874321,AntiMemory,newWorld:true,respawn:true);yield return null;Open(null);
            bool oldRun=landscapeRun,oldHidden=hudHidden,oldFpsVisible=fpsVisible;bool? oldOverride=compactHudVerificationOverride;
            bool hadPref=PlayerPrefs.HasKey(CompactHudPref);int oldPref=PlayerPrefs.GetInt(CompactHudPref,0);
            KeyCode[] actions={KeyCode.F,KeyCode.E,KeyCode.T,KeyCode.V,KeyCode.Tab,KeyCode.I,KeyCode.R,KeyCode.H,KeyCode.Y,KeyCode.X,KeyCode.Q};
            var bindings=new KeyCode[actions.Length];for(int i=0;i<actions.Length;i++)bindings[i]=GameKeys.Physical(actions[i]);
            IEnumerator Capture(string label)
            {
                if(Application.isBatchMode){Check(false,proof+"visible screenshot required: "+label);yield break;}
                yield return new WaitForEndOfFrame();
                var tex=ScreenCapture.CaptureScreenshotAsTexture();
                if(!tex){Check(false,proof+"real Game capture "+label);yield break;}
                string dir=Path.Combine(Application.temporaryCachePath,"Sector17CompactHUD");Directory.CreateDirectory(dir);
                var file=Path.Combine(dir,label+".png");byte[] png=tex.EncodeToPNG();Destroy(tex);File.WriteAllBytes(file,png);
                Check(png.Length>1024,proof+"actual Game screenshot "+label);Debug.Log("COMPACT HUD EVIDENCE: "+file);
            }
            try
            {
                // Existing isolation path pauses gameplay for identical frames of the actual Expedition; no PlayerPrefs writes.
                landscapeRun=true;
                if(hudHidden)ToggleHudShortcut(true,true);
                health=MaxHealth*.64f;stamina=MaxStamina*.38f;energy=MaxEnergy*.71f;
                int originalDash=learned[(int)Perk.Dash],originalPulse=learned[(int)Perk.Pulse];
                learned[(int)Perk.Dash]=1;learned[(int)Perk.Pulse]=1;dashAt=Time.time+1.4f;pulseAt=Time.time+2.9f;scanUntil=Time.time+4.4f;
                var data=ReadCompactVitals();Check(data.Health==health&&data.Stamina==stamina&&data.Energy==energy&&
                    data.HealthMax==MaxHealth&&data.StaminaMax==MaxStamina&&data.EnergyMax==MaxEnergy,
                    proof+"readout exactly uses actual character stats and dynamic caps, no invented water/food meters");
                Check(ReadCompactScan().Title.Contains(GameKeys.Label(KeyCode.I))&&ReadCompactDash().Title.Contains(GameKeys.Label(KeyCode.R))&&
                    ReadCompactPulse().Title.Contains(GameKeys.Label(KeyCode.H))&&!ReadCompactDash().Ready&&!ReadCompactPulse().Ready,
                    proof+"actual existing skill bindings and cooldown states (scanner I, dash R/Alt+R, pulse H)");
                foreach(var res in new[]{new Vector2(1920,1080),new Vector2(2560,1080),new Vector2(1024,768)})
                {
                    float s=Mathf.Min(res.x/1280f,res.y/720f),right=1280+(res.x-1280*s)*.5f/s,bottom=720+(res.y-720*s)*.5f/s;
                    var r=CompactHudBounds(right,bottom,true);var vehicle=CompactHudBounds(right,bottom,false);
                    Check(r.x>=956-.01f&&r.xMax<=right&&r.y>=0&&r.yMax<=bottom-111&&vehicle.yMax<=bottom-111,
                        proof+"safe area and legacy bottom-right readout at "+res.x+"x"+res.y);
                }
                int classic=classicHudFrames;compactHudVerificationOverride=false;yield return null;yield return new WaitForEndOfFrame();
                Check(classicHudFrames>classic&&!CompactHudEnabled,proof+"classic branch remains actual legacy HUD");
                yield return Capture("Classic");
                int classicShown=classicHudFrames;
                Check(ToggleHudShortcut(true,true),proof+"F1 also hides classic HUD");
                yield return null;yield return new WaitForEndOfFrame();
                Check(hudHidden&&classicHudFrames==classicShown,proof+"classic IMGUI path stops drawing");
                Check(ToggleHudShortcut(true,true),proof+"classic F1 restores visibility");
                int compact=compactHudFrames;compactHudVerificationOverride=true;yield return null;yield return new WaitForEndOfFrame();
                Check(compactHudFrames>compact&&CompactHudEnabled&&compactLastDraw.Health==health&&compactLastDraw.Stamina==stamina&&compactLastDraw.Energy==energy,
                    proof+"actual compact OnGUI render uses same live stats");
                yield return Capture("Compact");
                Check(rustHud&&!rustHud.SkillsVisible,proof+"permanent ability strip disabled; skills still retain bindings");
                float oldRoleCooldown=state.roleCooldown,oldErase=eraseLeft,oldRage=rageLeft;
                string oldNotice=notice;float oldNoticeUntil=noticeUntil;
                try{
                    state.roleCooldown=0;eraseLeft=0;rageLeft=0;
                    Check(string.IsNullOrEmpty(ActiveRoleHudStatus()),proof+"no persistent role-ready key readout");
                    state.roleCooldown=2;
                    Check(!string.IsNullOrEmpty(ActiveRoleHudStatus()),proof+"active role cooldown readout retained");
                    ArrivalNotice();
                    Check(!notice.Contains("[")&&notice.Contains("лаборатории"),proof+"arrival context kept without key list");
                }finally{state.roleCooldown=oldRoleCooldown;eraseLeft=oldErase;rageLeft=oldRage;notice=oldNotice;noticeUntil=oldNoticeUntil;}
                int shown=compactHudFrames;
                bool fpsWasVisible=fpsVisible;fpsVisible=true;
                Check(ToggleHudShortcut(true,true),proof+"F1 input toggles hidden HUD");
                yield return null;yield return new WaitForEndOfFrame();
                Check(hudHidden&&!RustHudVisible()&&rustHud&&!rustHud.Canvas.enabled&&compactHudFrames==shown&&fpsVisible,
                    proof+"hidden state suppresses IMGUI and retained canvas without changing FPS preference");
                yield return Capture("FullHudHidden");
                Open(Panel.Pause);yield return null;yield return new WaitForEndOfFrame();
                Check(panel==Panel.Pause&&!rustHud.Canvas.enabled,proof+"Escape destination pause remains available when HUD is hidden");
                yield return Capture("FullHudHiddenPause");
                Open(null);
                Check(ToggleHudShortcut(true,true),proof+"F1 reverses hidden HUD");
                yield return null;yield return new WaitForEndOfFrame();
                Check(!hudHidden&&rustHud.Canvas.enabled&&compactHudFrames>shown&&fpsVisible,
                    proof+"HUD and previous FPS setting return");
                fpsVisible=fpsWasVisible;
                var signRoot=new GameObject("Hidden sign proof");
                try{
                    var sign=IndustrialArt.Sign(signRoot.transform,"Табличка",Vector3.zero,.1f,Color.white);
                    sign.text="Изменяемая надпись";
                    Check(sign.GetComponent<MeshRenderer>().forceRenderingOff&&sign.text=="Изменяемая надпись",
                        proof+"world lettering does not render even when updated; metadata preserved");
                }finally{Destroy(signRoot);}

                bool intact=true;for(int i=0;i<actions.Length;i++)intact&=GameKeys.Physical(actions[i])==bindings[i];
                Check(intact,proof+"all interaction/chat/voice/menu/ability bindings unchanged");
                int count=compactHudFrames;Open(Panel.Inventory);yield return null;yield return new WaitForEndOfFrame();
                Check(panel==Panel.Inventory&&compactHudFrames==count,proof+"inventory/menu retains independent UI and compact HUD does not intercept");
                Open(null);learned[(int)Perk.Dash]=originalDash;learned[(int)Perk.Pulse]=originalPulse;
                Check(PlayerPrefs.HasKey(CompactHudPref)==hadPref&&PlayerPrefs.GetInt(CompactHudPref,0)==oldPref,
                    proof+"verification did not modify user's display preference");
            }
            finally{fpsVisible=oldFpsVisible;if(hudHidden!=oldHidden){hudHidden=oldHidden;if(monitor)monitor.HudHidden=oldHidden;}landscapeRun=oldRun;compactHudVerificationOverride=oldOverride;}
        }
    }
}