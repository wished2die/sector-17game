using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        bool bindingMenu;
        int bindingCapture=-1,bindingEscapeFrame=-1;
        string bindingMessage="";
        Vector2 bindingScroll;

        bool CloseKeybindingLayer(){
            if(bindingEscapeFrame==Time.frameCount)return true;
            if(!bindingMenu)return false;
            bindingEscapeFrame=Time.frameCount;
            if(bindingCapture>=0){bindingCapture=-1;bindingMessage="Назначение отменено.";}
            else bindingMenu=false;
            return true;
        }

        void KeybindingScreen(){
            var e=Event.current;
            if(bindingCapture>=0 && e.type==EventType.KeyDown){
                if(e.keyCode==KeyCode.Escape){CloseKeybindingLayer();e.Use();}
                else if(e.keyCode!=KeyCode.None){
                    if(GameKeys.Save(bindingCapture,e.keyCode,out bindingMessage))bindingCapture=-1;
                    e.Use();
                }
            }
            Frame("Управление","НАСТРОЙКИ   /   КЛАВИШИ");
            Label(120,147,1030,28,bindingCapture<0?"Нажмите на клавишу действия, затем выберите новую клавишу.":"Нажмите новую клавишу. Esc отменяет назначение.",text,bindingCapture<0?Ink:Signal);
            const int rh=40; int rows=(GameKeys.Rows.Length+1)/2;
            bindingScroll=GUI.BeginScrollView(new Rect(120,190,1036,342),bindingScroll,new Rect(0,0,1004,rh*rows));
            for(int i=0;i<GameKeys.Rows.Length;i++){
                var row=GameKeys.Rows[i];int x=(i%2)*506,y=(i/2)*rh;
                Label(x,y+3,318,33,row.Name,small);
                if(Button(x+321,y+1,158,33,bindingCapture==i?"Нажмите…":GameKeys.Label(row.Id),bindingCapture==i)){
                    bindingCapture=i;bindingMessage="";
                }
            }GUI.EndScrollView();
            Label(122,539,1026,42,bindingMessage.Length>0?bindingMessage:"F1 — скрыть/вернуть HUD. Esc, консоль, мышь и цифры пояса зарезервированы.",small,Muted);
            if(Button(121,586,180,43,"Назад",true)){bindingMenu=false;bindingCapture=-1;}
            if(Button(757,586,367,43,"Сбросить клавиши по умолчанию")){
                GameKeys.Reset();bindingCapture=-1;bindingMessage="Стандартные клавиши восстановлены.";
            }
        }
    }
}
