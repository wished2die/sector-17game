using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        float rustPanelChangedAt = -10;
        int rustHoveredControl, rustHoverFrame = -100;
        AudioSource rustInterfaceAudio;
        Texture2D rustFieldNormal, rustFieldFocus;
        GUISkin rustLegacySkin;
        /// <summary>Shared, non-interactive industrial panel artwork for legacy window controls.</summary>
        static void RustPanel(Rect area, Color tint, Color border, float grainStrength = .14f)
        {
            if (area.width < 2 || area.height < 2) return;
            Fill(area,border);
            Rect interior = new Rect(area.x+1,area.y+1,area.width-2,area.height-2);
            Fill(interior,tint);
            if (Event.current.type != EventType.Repaint || RustUITheme.Grain == null) return;
            Color previous = GUI.color;
            GUI.color = new Color(.39f,.40f,.41f,grainStrength*.24f);
            GUI.DrawTextureWithTexCoords(interior,RustUITheme.Grain,new Rect(0,0,Mathf.Max(1,interior.width/280f),Mathf.Max(1,interior.height/280f)));
            GUI.color=previous;
        }
        // The small dark control backings are mathematical borders, not substitute artwork.
        // All large decorative surfaces use the licensed grain image.
        void RustApplyFieldStyle(GUIStyle style)
        {
            if(!rustFieldNormal)rustFieldNormal=RustFieldBacking(new Color32(20,22,24,255),new Color32(54,58,62,255));
            if(!rustFieldFocus)rustFieldFocus=RustFieldBacking(new Color32(27,29,31,255),RustAccent);
            style.border=new RectOffset(1,1,1,1);
            style.normal.background=style.hover.background=style.active.background=rustFieldNormal;
            style.focused.background=rustFieldFocus;
            style.normal.textColor=style.hover.textColor=style.active.textColor=style.focused.textColor=Ink;
        }
        GUISkin RustSkin()
        {
            if(rustLegacySkin)return rustLegacySkin;
            rustLegacySkin=Instantiate(GUI.skin);rustLegacySkin.name="Sector17 Industrial UI";rustLegacySkin.hideFlags=HideFlags.HideAndDontSave;
            rustLegacySkin.font=RustUITheme.LegacyFont;
            RustApplyFieldStyle(rustLegacySkin.textField);RustApplyFieldStyle(rustLegacySkin.textArea);
            RustApplyFieldStyle(rustLegacySkin.button);RustApplyFieldStyle(rustLegacySkin.horizontalSlider);RustApplyFieldStyle(rustLegacySkin.horizontalSliderThumb);
            RustApplyFieldStyle(rustLegacySkin.verticalScrollbar);RustApplyFieldStyle(rustLegacySkin.verticalScrollbarThumb);
            RustApplyFieldStyle(rustLegacySkin.horizontalScrollbar);RustApplyFieldStyle(rustLegacySkin.horizontalScrollbarThumb);
            return rustLegacySkin;
        }
        static Texture2D RustFieldBacking(Color inside,Color border)
        {
            var t=new Texture2D(3,3,TextureFormat.RGBA32,false){name="Sector17 UI control border",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var p=new Color[9];for(int i=0;i<9;i++)p[i]=i==4?inside:border;
            t.SetPixels(p);t.Apply(false,true);return t;
        }
        void RustButtonFeedback(Rect rect,bool hover,bool pressed)
        {
            if(verifying || Application.isBatchMode || !Application.isPlaying || !Application.isFocused) return;
            bool play=pressed;
            if(hover && Event.current.type==EventType.Repaint)
            {
                int id=rect.GetHashCode() ^ ((int)(panel??Panel.Main)<<16);
                play |= id!=rustHoveredControl || Time.frameCount-rustHoverFrame>2;
                rustHoveredControl=id;rustHoverFrame=Time.frameCount;
            }
            if(!play)return;
            if(!rustInterfaceAudio)
            {
                rustInterfaceAudio=gameObject.AddComponent<AudioSource>();rustInterfaceAudio.playOnAwake=false;
                rustInterfaceAudio.spatialBlend=0;rustInterfaceAudio.priority=180;
            }
            RustUITheme.PlayFeedback(rustInterfaceAudio,!pressed);
        }
        void RustReleaseSharedUI()
        {
            if(rustFieldNormal)Destroy(rustFieldNormal);if(rustFieldFocus)Destroy(rustFieldFocus);if(rustLegacySkin)Destroy(rustLegacySkin);
        }
    }
}
