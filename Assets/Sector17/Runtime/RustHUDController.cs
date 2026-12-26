using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sector17
{
    /// <summary>Range-local HUD adapter. Reads live skill, survival and vehicle state without consuming input.</summary>
    public sealed class RustHUDController : MonoBehaviour
    {
        RustPlayerController player;
        RustHudView view;
        TMP_Text nearby;
        readonly TMP_Text[] markers=new TMP_Text[24];
        readonly string[] markerTitles=new string[24];
        readonly int[] markerMetres=new int[24];
        float refreshAt;
        bool hudHidden;
        internal void SetHudHidden(bool hidden){hudHidden=hidden;if(view)view.Canvas.enabled=!hidden;}
        public CanvasScaler Scaler=>view?view.Scaler:null;
        public int ScannerMarkers {get;private set;}
        public int ScannerNearby {get;private set;}
        public bool CarPanelVisible=>view && view.CarVisible;
        public string PromptText=>view?view.Prompt:"";

        public void Initialize(RustPlayerController controller)
        {
            if(view)return;
            player=controller;view=RustHudView.Create(this,"RustHud.Range",false,()=>!hudHidden);
            nearby=RustHudView.Text("ScannerContacts",view.Root,new Vector2(.5f,1),0,-62,480,34,19,TextAlignmentOptions.Center,true);
            nearby.gameObject.SetActive(false);
            for(int i=0;i<markers.Length;i++)
            {
                markers[i]=RustHudView.Text("Contact"+i,view.Root,new Vector2(.5f,.5f),0,0,320,36,17,TextAlignmentOptions.Center,true);
                markers[i].color=new Color32(161,226,217,255);markers[i].gameObject.SetActive(false);
            }
        }
        void OnDestroy(){if(view)Destroy(view.gameObject);}
        void Update()
        {
            if(!view||!player)return;
            var s=player.Skills;var car=player.Vehicle.Occupied;
            view.Drive(car,car?car.SpeedKmh:0,car);
            bool refresh=Time.unscaledTime>=refreshAt;
            if(refresh)
            {
                refreshAt=Time.unscaledTime+.10f;
                view.Vital(0,s.Health,PlayerSkillsSystem.Maximum);view.Vital(1,s.Energy,PlayerSkillsSystem.Maximum);
                view.Vital(2,s.Water,PlayerSkillsSystem.Maximum);view.Vital(3,s.Food,PlayerSkillsSystem.Maximum);
                view.PromptLine(player.Prompt);
            }
            int old=ScannerMarkers;ScannerMarkers=ScannerNearby=0;
            if(s.Scanning && player.View)
            {
                var candidates=RustRangeInteractable.Active;
                for(int i=0;i<candidates.Count;i++)
                {
                    var item=candidates[i];if(!item||!item.isActiveAndEnabled)continue;
                    float dist=Vector3.Distance(player.transform.position,item.Marker);if(dist>PlayerSkillsSystem.ScanRadius)continue;
                    ScannerNearby++;if(ScannerMarkers>=markers.Length)continue;
                    var screen=player.View.WorldToScreenPoint(item.Marker);if(screen.z<=0||screen.x<0||screen.x>Screen.width||screen.y<0||screen.y>Screen.height)continue;
                    if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(view.Root,screen,null,out var p))continue;
                    int j=ScannerMarkers++;var t=markers[j];t.rectTransform.anchoredPosition=p;
                    if(!t.gameObject.activeSelf)t.gameObject.SetActive(true);
                    int metres=Mathf.RoundToInt(dist);
                    if(markerMetres[j]!=metres || markerTitles[j]!=item.Title)
                    {markerTitles[j]=item.Title;markerMetres[j]=metres;t.text=item.Title+"  "+metres+" м";}
                }
            }
            if(nearby.gameObject.activeSelf!=s.Scanning)nearby.gameObject.SetActive(s.Scanning);
            if(s.Scanning && refresh)nearby.SetText("Объектов в 35 м: {0}",ScannerNearby);
            for(int i=ScannerMarkers;i<old;i++)markers[i].gameObject.SetActive(false);
        }
    }
}
