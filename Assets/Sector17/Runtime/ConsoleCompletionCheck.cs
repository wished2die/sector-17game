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

        IEnumerator VerifyConsoleCompletion()
        {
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
                bool f1=HandleConsoleShortcut(true,true,true,false,"",++frame);
                Check(ignored && f1 && panel==Panel.Console,tag+"Tab completion only routes in the console, and F1 remains the console shortcut");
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
                bool wrap=ConsoleCompletionTab(caret,caret,++frame,out caret) && consoleInput.TrimEnd()=="summon car jeep";
                bool reverse=ConsoleCompletionTab(caret,caret,++frame,out caret,KeyCode.Tab,EventModifiers.Shift) &&
                    consoleInput.TrimEnd()=="summon car pickup";
                Check(jeep && jeepHint && pickupHint && mirrored && pickup && wrap && reverse && panel==Panel.Console &&
                    world.SummonedCarCount==oldCars && lastCommand==oldHistory,
                    tag+"both vehicle options are offered, repeated Tab cycles and wraps, and a duplicate event does not advance twice");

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
                yield return CaptureFrame("console-completion");
                SubmitConsoleCommand();
                Check(pending && lastCommand=="summon car pickup" && consoleInput=="" &&
                    (world.SummonedCarCount==oldCars+1 || consoleResult.Contains("нет сухой")) &&
                    panel==Panel.Console,tag+"only explicit Enter dispatches the completed command through the actual console parser");
                bool closed=HandleConsoleShortcut(true,true,true,false,"",++frame);
                Check(closed && !panel.HasValue,tag+"F1 still closes the console after using completion");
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
