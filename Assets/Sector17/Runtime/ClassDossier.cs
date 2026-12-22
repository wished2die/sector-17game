using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        Texture2D dossierSheet, tornFile;
        Font dossierHand;
        static readonly string[] AbilityNames = {
            "Стирание присутствия", "Рывок вне поля зрения", "Ярость взгляда", "Фазовый шаг", "Полевой реаниматор"
        };
        static readonly string[] RoleDetails = {
            "Не дай ему тебя видеть! У тебя 30 секунд. Спрячься на две — он забудет. Покажешься снова — всё сначала.",
            "Жди… Все должны отвернуться. Даже свои! Только тогда рвись вперёд. До 5 метров. Сразу в укрытие!",
            "Он смотрит уже 3 секунды? Бей ЕГО! Вблизи удар вдвое сильнее. Ты на 50% быстрее. У тебя 8 секунд!",
            "Дверь заперта? Встань лицом к ней. Не дальше 1,5 м. Шагни насквозь! Тонкие стены тоже. За ними должно быть место.",
            "Упал свой? Спасай! Подойди на 1,8 м. У тебя 15 секунд после падения. Мёртвого врага тоже поднимешь. На 30 секунд он твой."
        };
        static readonly string[] RoleInstructions = {
            "Клавиша Z   /   200 энергии", "Клавиша Z", "Пассивно", "Клавиша Z", "Клавиша Z"
        };
        static readonly string[] RecoveryTimes = { "5 мин", "50 с", "1 мин", "10 мин", "7 мин" };

        void DossierTile(Rect rect, int tile)
        {
            if (dossierSheet == null) return;
            GUI.DrawTextureWithTexCoords(rect,dossierSheet,
                new Rect(tile%3/3f+.012f, tile<3 ? .518f : .018f, 1f/3-.024f, .464f));
        }

        // Stable strokes across repaints, independent of the world's random sequence.
        void Scrawl(float x, float y, float width, float height, string value, GUIStyle style, Color ink)
        {
            if (Event.current.type != EventType.Repaint) return;
            var original = GUI.matrix;
            var random = new System.Random((int)x + state.role * 127 + (int)y);
            float Shake() => (float)random.NextDouble() * 2 - 1;
            var glyph = new GUIContent();
            var hand = new GUIStyle(style) { wordWrap = false, clipping = TextClipping.Overflow };
            float em = hand.fontSize;
            float line = em * 1.48f;
            float left = x, baseline = y, slope = -.012f;
            foreach (var word in value.Split(' '))
            {
                glyph.text = word;
                float length = hand.CalcSize(glyph).x;
                if (left > x && left + length > x + width)
                {
                    left = x + 5 * Shake();
                    baseline += line;
                    slope = .018f * Shake();
                }
                float tilt = Shake() * .18f;
                float lift = Shake() * .09f;
                foreach (char letter in word)
                {
                    glyph.text = letter.ToString();
                    float advance = hand.CalcSize(glyph).x;
                    float top = baseline + (left-x)*slope + em*(lift + .066f*Shake());
                    var pivot = new Vector3(left+advance*.5f,top+em*.8f,0);
                    var stroke = Matrix4x4.identity;
                    stroke.m01 = tilt + .14f*Shake();
                    stroke.m10 = .17f*Shake();
                    stroke.m11 = 1.07f + .18f*Shake();
                    stroke.m00 = .97f + .11f*Shake();
                    GUI.matrix = original * Matrix4x4.Translate(pivot) * stroke * Matrix4x4.Translate(-pivot);
                    ink.a = Mathf.Min(1, .93f + .23f*Shake());
                    Label(left,top,advance+12,height,glyph.text,hand,ink);
                    if (Shake() > .38f)
                    {
                        ink.a = .53f;
                        Label(left+.85f,top+.65f,advance+12,height,glyph.text,hand,ink);
                    }
                    left += advance * (.94f + .065f*Shake());
                }
                left += em * (.4f + .12f*Shake());
            }
            GUI.matrix = original;
        }

        void DrawDossier()
        {
            if (dossierSheet == null) dossierSheet = Resources.Load<Texture2D>("Sector17/Dossier");
            if (tornFile == null) tornFile = Resources.Load<Texture2D>("Sector17/TornFile");
            if (dossierHand == null) dossierHand = Font.CreateDynamicFontFromOSFont(new[] { "Segoe Script", "Comic Sans MS", "Segoe UI" }, 26) ?? body.font;
            int i = state.role - AntiMemory;
            string number = RoleName(state.role);
            var carbon = new Color(.073f,.09f,.136f);
            var stamp = new Color(.52f,.105f,.065f);
            var faded = new Color(.19f,.15f,.12f);
            Fill(new Rect(-uiPadX/uiScale,-uiPadY/uiScale,Screen.width/uiScale,Screen.height/uiScale),new Color(.01f,.016f,.014f,.79f));
            var tint = GUI.color;
            GUI.color = new Color(0,0,0,.8f);
            GUI.DrawTexture(new Rect(71,12,1160,708),tornFile);
            GUI.color = tint;
            GUI.DrawTexture(new Rect(60,2,1160,708),tornFile);
            var mono = new GUIStyle(small);
            var print = new GUIStyle(body) {font=dossierHand,fontSize=22,alignment=TextAnchor.UpperLeft};
            var bold = new GUIStyle(header) {fontSize=29};
            var pen = new GUIStyle(print) {fontSize=30,fontStyle=FontStyle.Bold,wordWrap=false};
            var code = new GUIStyle(pen) {fontSize=59};
            mono.normal.textColor = print.normal.textColor = bold.normal.textColor = pen.normal.textColor = code.normal.textColor = Color.white;
            Label(270,70,585,40,"ФОНД SCP    /    СЕКТОР 17",bold,carbon);
            Label(272,111,585,23,"ВНУТРЕННИЙ АРХИВ     •     ЛИЧНОЕ ДЕЛО     /     ФОРМА 17-А",mono,faded);
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(-4,new Vector2(973,103));
            Fill(new Rect(863,79,222,46),stamp);
            Label(882,83,205,36,"СОВ. СЕКРЕТНО",new GUIStyle(bold){fontSize=23},Color.white);
            GUI.matrix = matrix;
            Fill(new Rect(178,150,912,3),carbon);
            GUIUtility.RotateAroundPivot(-3,new Vector2(343,353));
            Fill(new Rect(182,193,330,330),new Color(.12f,.09f,.07f,.52f));
            Fill(new Rect(178,188,330,330),new Color(.82f,.77f,.64f));
            DossierTile(new Rect(185,195,316,316),i);
            Fill(new Rect(277,178,128,30),new Color(.69f,.56f,.33f,.69f));
            Scrawl(208,520,320,42,"Снимок 01  /  SCP-" + number,new GUIStyle(print){fontSize=18,wordWrap=false},carbon);
            GUI.matrix = matrix;
            Label(548,177,500,24,"НАЗНАЧЕННЫЙ КЛАСС",mono,stamp);
            GUIUtility.RotateAroundPivot(-1.5f,new Vector2(550,340));
            Scrawl(545,190,480,90,number,code,carbon);
            Scrawl(548,273,540,54,AbilityNames[i],pen,carbon);
            while (print.fontSize > 16 && print.CalcHeight(new GUIContent(RoleDetails[i]),510) > 155) print.fontSize--;
            Scrawl(550,327,528,158,RoleDetails[i],print,carbon);
            GUI.matrix = matrix;
            print.fontSize = 21;
            Fill(new Rect(550,488,540,1),faded);
            Label(550,501,310,24,"АКТИВАЦИЯ",mono,stamp);
            Label(922,501,168,24,"ПЕРЕЗАРЯДКА",mono,stamp);
            Scrawl(550,529,370,38,RoleInstructions[i],print,carbon);
            Scrawl(922,529,163,38,RecoveryTimes[i],print,carbon);
            Fill(new Rect(178,578,912,2),carbon);
            Label(265,603,490,28,"ЭКЗ. 01     /     ТОЛЬКО ДЛЯ СЛУЖЕБНОГО ПОЛЬЗОВАНИЯ",mono,faded);
            if (Button(762,596,328,52,"[Enter]   Приступить к заданию",true)) Open(null);
        }
    }
}
