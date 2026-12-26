using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const int ActorLayer=28;
        int intakeFace,intakeSkin,intakeHair, photoLook=-1, previewLook=-1, worldLook=-1;
        GameObject dWorld;
        Texture2D intakePhoto;
        int testDefaultLook;
        static int LookKey(int f,int s,int h)=>f+16*s+256*h;
        int DefaultLook => SaveDisk.TestMode ? testDefaultLook : PlayerPrefs.GetInt("sector17.intake.v1",0);
        static void UnpackLook(int key,out int face,out int skin,out int hair)
        {
            face=Mathf.Clamp(key&15,0,DClassArt.FaceCount-1);
            skin=Mathf.Clamp((key>>4)&15,0,DClassArt.SkinCount-1);
            hair=Mathf.Clamp((key>>8)&15,0,DClassArt.HairCount-1);
        }
        void DropIntakePreview()
        {
            if(intakePhoto!=null) Destroy(intakePhoto);
            intakePhoto=null; previewLook=-1;
        }
        void PreviewIntake()
        {
            int key=LookKey(intakeFace,intakeSkin,intakeHair);
            if(intakePhoto!=null && previewLook==key) return;
            DropIntakePreview();
            intakePhoto=InventoryStudio.Photograph(art,intakeFace,intakeSkin,intakeHair);
            previewLook=key;
        }
        void StartIntake()
        {
            UnpackLook(DefaultLook,out intakeFace,out intakeSkin,out intakeHair);
            Open(Panel.Intake); PreviewIntake();
        }
        void ChangeIntake(int field,int delta)
        {
            int Cycle(int value,int count)=>(value+delta+count)%count;
            if(field==0) intakeFace=Cycle(intakeFace,DClassArt.FaceCount);
            if(field==1) intakeSkin=Cycle(intakeSkin,DClassArt.SkinCount);
            if(field==2) intakeHair=Cycle(intakeHair,DClassArt.HairCount);
            PreviewIntake();
        }
        void AcceptIntake()
        {
            if(panel!=Panel.Intake || started) return;
            int key=LookKey(intakeFace,intakeSkin,intakeHair);
            if(SaveDisk.TestMode)testDefaultLook=key;
            else {PlayerPrefs.SetInt("sector17.intake.v1",key);PlayerPrefs.Save();}
            NewExpedition();
        }
        void DressPlayer()
        {
            state.dFace=Mathf.Clamp(state.dFace,0,DClassArt.FaceCount-1);
            state.dSkin=Mathf.Clamp(state.dSkin,0,DClassArt.SkinCount-1);
            state.dHair=Mathf.Clamp(state.dHair,0,DClassArt.HairCount-1);
            int key=LookKey(state.dFace,state.dSkin,state.dHair);
            if(dWorld==null || worldLook!=key)
            {
                if(dWorld!=null){dWorld.SetActive(false);Destroy(dWorld);}
                dWorld=ExpeditionSurvivorVisual.Build(art,pawn,state.dFace,state.dSkin,state.dHair);
                ExpeditionSurvivorVisual.SetLocalLayers(dWorld,ActorLayer);
                eye.cullingMask &= ~(1<<ActorLayer);
                worldLook=key;
            }
            dWorld.SetActive(true);
            DressViewArm(state.dSkin);
            BindExpeditionSurvivor();
        }
        static readonly string[] FaceNames={"Овальное","Угловатое","Вытянутое","True Adam"};
        internal static string IntakeFaceName(int face)=>FaceNames[Mathf.Clamp(face,0,FaceNames.Length-1)];
        static readonly string[] HairNames={"Без волос","Короткая стрижка","С пробором","Кудри"};
        void DrawIntake()
        {
            // Fixed virtual canvas, letterboxed by the same layout transform as the title.
            Color paper=new Color(.074f,.087f,.082f),line=new Color(.22f,.25f,.225f),muted=new Color(.67f,.72f,.66f);
            Color ember=new Color(.98f,.54f,.24f);
            Fill(new Rect(-uiPadX/uiScale,-uiPadY/uiScale,Screen.width/uiScale,Screen.height/uiScale),new Color(.028f,.037f,.034f,.97f));
            Label(66,34,740,23,"ФОНД SCP     /     СЕКТОР 17     /     РЕГИСТРАТУРА",small,muted);
            Label(63,66,780,61,"Личное дело класса D",header);
            Label(980,43,242,22,"ПРОТОКОЛ  17  :  01",small,ember);
            Fill(new Rect(64,134,1152,2),line);
            Fill(new Rect(64,154,484,480),paper);
            Fill(new Rect(85,170,3,434),line);
            for(int i=0;i<19;i++)Fill(new Rect(88,182+i*21,i%3==0?18:8,1),line);
            Label(107,162,200,28,"АНФАС  /  D",small,muted);
            DrawPackPreview(new Rect(148,173,323,445),true);
            Label(106,601,410,27,"УЧЁТНАЯ СЪЁМКА    •    ОТДЕЛ КОНТРОЛЯ",small,muted);
            Label(589,156,614,41,"Внешность",header);
            Label(590,205,600,28,"Выбор сохранится. Новые варианты внешности в разработке.",small,muted);
            void Row(int index,float y,string label,string current)
            {
                Fill(new Rect(590,y,624,1),line);
                Label(592,y+16,195,26,label,small,muted);
                Label(592,y+40,438,37,current,text);
                if(Button(1094,y+22,48,42,"‹")) ChangeIntake(index,-1);
                if(Button(1154,y+22,48,42,"›")) ChangeIntake(index,1);
            }
            Row(0,249,"ЧЕРТЫ ЛИЦА",intakeFace==3?IntakeFaceName(intakeFace)+" (авторская адаптация)":IntakeFaceName(intakeFace));
            Row(1,340,"ТОН КОЖИ",(intakeSkin+1).ToString("00")+"  /  "+DClassArt.SkinCount.ToString("00"));
            for(int i=0;i<DClassArt.SkinCount;i++)
            {
                ColorUtility.TryParseHtmlString(DClassArt.SkinHex(i),out Color tone);
                Fill(new Rect(744+i*28,385,22,17),tone);
                if(i==intakeSkin) Fill(new Rect(744+i*28,406,22,2),ember);
            }
            Row(2,431,"Волосы (сохранённый индекс)",HairNames[intakeHair]);
            Label(592,505,610,16,"Индекс сохраняется; модель волос пока одна.",small,muted);
            Fill(new Rect(590,522,624,1),line);
            if(Button(590,558,147,51,"Назад")) CancelWorldIntake();
            if(Button(754,558,449,51,"Начать экспедицию",true)) AcceptIntake();
            Label(64,655,1030,28,"S17   /   УПРАВЛЕНИЕ СОДЕРЖАНИЕМ",small,muted);
        }
    }
}
