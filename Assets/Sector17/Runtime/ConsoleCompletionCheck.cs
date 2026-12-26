using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string CompletionProof="console completion: ";

        bool ConsoleCompletionTab(int cursor,int selection,int frame,out int nextCaret,KeyCode key=KeyCode.Tab,EventModifiers mods=EventModifiers.None)
        {
            var e=new Event{type=EventType.KeyDown,keyCode=key,character='\t',modifiers=mods};
            return RouteConsoleCompletionEvent(e,cursor,selection,frame,out nextCaret) && e.type==EventType.Used;
        }

        bool ConsoleCompleted(string seed,string expected,ref int frame)
        {
            ResetConsoleCompletion();
            consoleInput=seed;
            bool used=ConsoleCompletionTab(seed.Length,seed.Length,++frame,out int caret);
            return used && consoleInput.TrimEnd()==expected && caret==consoleInput.Length;
        }

        IEnumerator VerifyConsoleStandalone()
        {
            if(!verifying||!SaveDisk.TestMode){Check(false,CompletionProof+"isolated runner required");yield break;}
            string oldDir=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"Sector17-Console-"+Guid.NewGuid().ToString("N"));
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;verifyUrbanStyleVersion=2;verifyWorldLayoutVersion=3;
                if(!OpenWildFixture(1,781433)){Check(false,CompletionProof+"failed to open disposable world");yield break;}
                yield return VerifyConsoleCompletion();
            }finally{if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;}
        }

        void VerifyConsoleTabSelection()
        {
            var was=panel;string draft=consoleInput;int oldFrame=completionTabFrame,frame=Time.frameCount+40;
            try{
                Open(Panel.Console);ResetConsoleCompletion();var editor=new TextEditor();
                Event Key(EventType t,KeyCode k,char c)=>new Event{type=t,keyCode=k,character=c};
                bool Tab(EventType t){
                    var e=Key(t,KeyCode.Tab,'\t');return HandleConsoleTabEditor(e,editor,frame)&&e.type==EventType.Used;
                }
                consoleInput="su";editor.text=consoleInput;editor.SelectAll();
                bool fill=Tab(EventType.KeyDown)&&consoleInput=="summon "&&editor.cursorIndex==7&&editor.selectIndex==7;
                // Reproduce the focus-select-all that occurs inside the real IMGUI TextField.
                editor.SelectAll();FinishConsoleTabCaret(editor,true);bool release=Tab(EventType.KeyUp);
                editor.ReplaceSelection("c");
                Check(fill&&release&&editor.text=="summon c",CompletionProof+"Tab completes a previously selected line, keeps the caret after IMGUI refocus, and the next typed character appends");
                ResetConsoleCompletion();frame++;consoleInput="nonesuch typed suffix";editor.text=consoleInput;editor.SelectAll();
                bool unknown=Tab(EventType.KeyDown);editor.SelectAll();FinishConsoleTabCaret(editor,true);
                Check(unknown&&editor.text==consoleInput&&editor.selectIndex==consoleInput.Length&&editor.cursorIndex==editor.selectIndex,
                    CompletionProof+"a no-match Tab collapses selection even when the command text did not change");
                ResetConsoleCompletion();frame++;consoleInput="summon c pickup";editor.text=consoleInput;editor.selectIndex=editor.cursorIndex=8;
                bool mid=Tab(EventType.KeyDown);FinishConsoleTabCaret(editor,true);editor.ReplaceSelection("!");
                Check(mid&&editor.text=="summon car! pickup",CompletionProof+"Tab inside a line leaves the caret after the completed token and preserves its suffix");
                editor.SelectAll();var ctrlA=Key(EventType.KeyDown,KeyCode.A,(char)0);ctrlA.modifiers=EventModifiers.Control;
                bool native=!HandleConsoleTabEditor(ctrlA,editor,++frame)&&ctrlA.type==EventType.KeyDown;
                FinishConsoleTabCaret(editor,true);editor.ReplaceSelection("new");
                Check(native&&editor.text=="new",CompletionProof+"explicit Ctrl+A and replacing a selection still work outside Tab");
            }finally{Open(was);ResetConsoleCompletion();completionTabFrame=oldFrame;consoleInput=draft;}
        }

        IEnumerator VerifyConsoleCompletion()
        {
            VerifyConsoleTabSelection();
            const string tag=CompletionProof;
            var oldPanel=panel;string oldDraft=consoleInput,oldResult=consoleResult,oldHistory=lastCommand;
            bool oldCreative=creativeMode;
            int oldToggle=consoleToggleFrame,oldCompletionFrame=completionTabFrame;
            int frame=Time.frameCount+20;
            int oldCars=world.SummonedCarCount;
            try
            {
                Open(null);
                ResetConsoleCompletion();
                consoleInput="su";
                var off=new Event{type=EventType.KeyDown,keyCode=KeyCode.Tab};
                bool ignored=!RouteConsoleCompletionEvent(off,2,2,++frame,out _) && off.type==EventType.KeyDown;
                bool grave=HandleConsoleShortcut(true,true,true,"",++frame);
                Check(ignored && grave && panel==Panel.Console,tag+"Tab completion only routes in the console; grave/Ё remains the console shortcut");
                if(panel!=Panel.Console)yield break;

                ResetConsoleCompletion();
                consoleInput="";
                bool hintOnly=ConsoleCompletionTab(0,0,++frame,out int hintCaret) && consoleInput=="" &&
                    hintCaret==0 && ConsoleCompletionChoices.Count>4 && ConsoleCompletionHint().StartsWith("Варианты",StringComparison.Ordinal);
                bool acceptHint=ConsoleCompletionTab(0,0,++frame,out _) && consoleInput.TrimEnd()=="summon";
                Check(hintOnly && acceptHint && world.SummonedCarCount==oldCars && lastCommand==oldHistory,
                    tag+"the first Tab on an empty prompt only displays command hints, another Tab enters the first choice");

                bool command=ConsoleCompleted("su","summon",ref frame);
                bool car=ConsoleCompleted("summon c","summon car",ref frame);
                bool remove=ConsoleCompleted("despawn c","despawn cars",ref frame);
                Check(command && car && remove && panel==Panel.Console && world.SummonedCarCount==oldCars &&
                    lastCommand==oldHistory && consoleResult==oldResult,
                    tag+"simple command and vehicle prefixes fill without executing or opening inventory");

                ResetConsoleCompletion();
                consoleInput="su";
                int chainCaret=consoleInput.Length;
                bool firstStep=ConsoleCompletionTab(chainCaret,chainCaret,++frame,out chainCaret) &&
                    consoleInput=="summon " && chainCaret==consoleInput.Length;
                bool secondStep=ConsoleCompletionTab(chainCaret,chainCaret,++frame,out chainCaret) &&
                    consoleInput=="summon car" && chainCaret==consoleInput.Length;
                consoleInput+=" ";chainCaret=consoleInput.Length;
                bool thirdStep=ConsoleCompletionTab(chainCaret,chainCaret,++frame,out chainCaret) &&
                    consoleInput.TrimEnd()=="summon car jeep" && chainCaret==consoleInput.Length;
                Check(firstStep && secondStep && thirdStep && panel==Panel.Console &&
                    world.SummonedCarCount==oldCars && lastCommand==oldHistory && consoleResult==oldResult,
                    tag+"Tabs complete summon, choose car among animal/vehicle candidates and, after a separating space, choose jeep without execution");

                ResetConsoleCompletion();
                consoleInput="summon car ";
                int caret=consoleInput.Length;
                bool jeep=ConsoleCompletionTab(caret,caret,++frame,out caret) && consoleInput.TrimEnd()=="summon car jeep";
                bool jeepHint=false,pickupHint=false;
                foreach(string choice in ConsoleCompletionChoices){
                    jeepHint|=choice=="jeep";pickupHint|=choice=="pickup";
                }
                bool mirrored=ConsoleCompletionTab(caret,caret,frame,out caret,KeyCode.None) && consoleInput.TrimEnd()=="summon car jeep";
                bool pickup=ConsoleCompletionTab(caret,caret,++frame,out caret) && consoleInput.TrimEnd()=="summon car pickup";
                bool rustCar=ConsoleCompletionTab(caret,caret,++frame,out caret) && consoleInput.TrimEnd()=="summon car rustcar";
                bool wrap=ConsoleCompletionTab(caret,caret,++frame,out caret) && consoleInput.TrimEnd()=="summon car jeep";
                bool reverse=ConsoleCompletionTab(caret,caret,++frame,out caret,KeyCode.Tab,EventModifiers.Shift) &&
                    consoleInput.TrimEnd()=="summon car rustcar";
                Check(jeep && jeepHint && pickupHint && mirrored && pickup && rustCar && wrap && reverse && panel==Panel.Console &&
                    world.SummonedCarCount==oldCars && lastCommand==oldHistory,
                    tag+"all vehicle options are offered, repeated Tab cycles and wraps, and a duplicate event does not advance twice");

                bool ruVerb=ConsoleCompleted("при","призвать",ref frame);
                bool ruCar=ConsoleCompleted("саммон ма","саммон машину",ref frame);
                ResetConsoleCompletion();
                consoleInput="саммон машину ";caret=consoleInput.Length;
                bool ruJeep=ConsoleCompletionTab(caret,caret,++frame,out caret) && consoleInput.TrimEnd()=="саммон машину джип";
                bool ruPickup=ConsoleCompletionTab(caret,caret,++frame,out caret) && consoleInput.TrimEnd()=="саммон машину пикап";
                Check(ruVerb && ruCar && ruJeep && ruPickup && world.SummonedCarCount==oldCars,
                    tag+"Russian prefixes and options work without switching layouts or executing commands");

                ResetConsoleCompletion();
                string unknown="как же это не команда";
                consoleInput=unknown;
                bool unchanged=ConsoleCompletionTab(unknown.Length,unknown.Length,++frame,out caret) &&
                    consoleInput==unknown && caret==unknown.Length;
                ResetConsoleCompletion();
                string selected="summon car pickup";consoleInput=selected;
                bool selection=ConsoleCompletionTab(selected.Length,1,++frame,out caret) && consoleInput==selected;
                ResetConsoleCompletion();
                consoleInput="summon c pickup";
                bool preserve=ConsoleCompletionTab(8,8,++frame,out caret) && consoleInput=="summon car pickup";
                Check(unchanged && selection && preserve && panel==Panel.Console,
                    tag+"unknown text, a multi-token selection and suffix text survive Tab without loss");

                ResetConsoleCompletion();
                consoleInput="summon car ";caret=consoleInput.Length;
                ConsoleCompletionTab(caret,caret,++frame,out caret);
                ConsoleCompletionTab(caret,caret,++frame,out caret);
                bool pending=consoleInput.Trim()=="summon car pickup" && world.SummonedCarCount==oldCars;
                noticeUntil=0;
                if(!(Application.isBatchMode&&Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-console-only")>=0))yield return CaptureFrame("console-completion");
                SubmitConsoleCommand();
                Check(pending && lastCommand=="summon car pickup" && consoleInput=="" &&
                    (world.SummonedCarCount==oldCars+1 || consoleResult.Contains("нет сухой")) &&
                    panel==Panel.Console,tag+"only explicit Enter dispatches the completed command through the actual console parser");
                HandleConsoleShortcut(true,false,false,"",++frame);
                bool closed=HandleConsoleShortcut(true,true,true,"",++frame);
                Check(closed && !panel.HasValue,tag+"grave/Ё still closes the console after using completion");
            }
            finally
            {
                if(oldCars==0 && world.SummonedCarCount>0)world.ClearSummonedCars();
                consoleToggleFrame=oldToggle;
                completionTabFrame=oldCompletionFrame;
                ResetConsoleCompletion();
                Open(oldPanel);
                consoleInput=oldDraft;consoleResult=oldResult;lastCommand=oldHistory;creativeMode=oldCreative;
            }
        }
    }
}
