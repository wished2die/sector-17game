using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        enum Perk { Root, Attribute, Might, Care, Armor, Anchor, Dash, Roll, Reach, Parry, Pulse, Study, Frequency, Range, Economy }

        sealed class Talent
        {
            internal int Parent, Branch;
            internal Vector2 Pos;
            internal Perk Perk;
            internal string RankLabel, Name, Text;
        }

        static readonly string[] BranchNames = { "Сила", "Ловкость", "Интеллект" };
        static readonly string[] MainEffects =
        {
            "Увеличивает запас здоровья, силу удара и скорость восстановления вне боя.",
            "Увеличивает скорость движения, запас и восстановление выносливости.",
            "Даёт 15 единиц энергии и ускоряет чтение записей."
        };
        static readonly string[] TalentNames =
        {
            "Пробуждение", "", "Натиск", "Хирург", "Сталь", "Опора", "Рывок", "Акробат", "Разгон", "Парирование",
            "Импульс", "Эрудиция", "Резонанс", "Радар", "Темп"
        };
        static readonly string[] TalentDesc =
        {
            "Открывает три направления подготовки. Центральный узел с противогазом изучается бесплатно.", "",
            "Усиливает каждый удар в ближнем бою на 4 единицы.",
            "Бинт восстанавливает на 5 единиц здоровья больше.",
            "Снижает получаемый от существ урон на 7%.",
            "Уменьшает отбрасывание при ударе на 25%.",
            "Нажмите R на земле, чтобы рвануть по направлению движения. В начале рывка вы уклоняетесь от атаки.",
            "Удлиняет перекат [V] и снижает его стоимость на 10 выносливости.",
            "Увеличивает дистанцию рывка примерно на 0,3 м.",
            "При ловкости от 5 появляется шанс отразить удар и оглушить атакующего. Затраты — 8 выносливости.",
            "Нажмите H, чтобы обнаружить цели и отбросить существ в радиусе 9 м. Затраты — 25 энергии. Перезарядка — 6 секунд.",
            "Даёт на 10% больше опыта за каждое открытие.",
            "Сокращает перезарядку импульса на 0,6 секунды.",
            "Расширяет радиус импульса на 2 м.",
            "Снижает расход выносливости при рывке на 3 и время перезарядки на 0,2 секунды."
        };
        // The three visor channels follow the same order as saved ranks.
        static readonly Color[] BranchColor = { new Color32(255,137,62,255), new Color32(241,217,74,255), new Color32(109,217,241,255) };
        const int AttributeRanks = 5;
        static readonly Talent[] Skills = CreateSkillTree();
        readonly int[] learned = new int[TalentNames.Length];
        int focusSkill;
        float skillZoom = 1;
        Vector2 skillPan;
        float pulseAt, dashAt, recoveryAt;
        Vector3 recoil;

        static Talent[] CreateSkillTree()
        {
            var set = new List<Talent>();
            int Add(int parent, int branch, Perk perk, Vector2 pos, int rank = 1)
            {
                bool main = perk == Perk.Attribute;
                string name = main ? BranchNames[branch] : TalentNames[(int)perk];
                set.Add(new Talent
                {
                    Parent=parent, Branch=branch, Perk=perk, Pos=pos,
                    Name=name + (main ? "   " + rank : rank==2 ? " II" : ""),
                    RankLabel=main ? rank.ToString() : null,
                    Text=main ? MainEffects[branch] : TalentDesc[(int)perk]
                });
                return set.Count-1;
            }
            Add(-1,-1,Perk.Root,Vector2.zero);
            for (int branch=0;branch<3;branch++)
            {
                float angle = branch * Mathf.PI * 2 / 3 - Mathf.PI*.5f;
                Vector2 dir = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                Vector2 side = new Vector2(-dir.y,dir.x);
                int parent=0;
                for (int rank=1;rank<=AttributeRanks;rank++)
                {
                    float d = rank * 47 + 4;
                    parent=Add(parent,branch,Perk.Attribute,dir*d,rank);
                    if (rank != 1 && rank != 3) continue;
                    for (int edge=0;edge<2;edge++)
                    {
                        Perk perk = (Perk)((int)Perk.Might + branch*4 + rank-1+edge);
                        float sign = edge==0 ? -1 : 1;
                        int child = Add(parent,branch,perk,dir*(d+20)+side*(sign*48));
                        if (perk==Perk.Parry) continue;
                        bool tempo = perk == Perk.Dash || perk == Perk.Roll;
                        Add(child,branch,tempo ? Perk.Economy : perk,dir*(d+47)+side*(sign*93),tempo?1:2);
                    }
                }
            }
            return set.ToArray();
        }

        int Level(Perk perk) => learned[(int)perk];

        void LoadSkills()
        {
            Array.Clear(learned,0,learned.Length);
            bool original = state.skills == null || state.skills.Length != Skills.Length;
            if (original) state.skills = new bool[Skills.Length];
            int[] migration = (int[])state.ranks.Clone();
            Array.Clear(state.ranks,0,state.ranks.Length);
            for (int i=0;i<Skills.Length;i++)
            {
                Talent skill = Skills[i];
                if (original && (i==0 || skill.Perk==Perk.Attribute && migration[skill.Branch]-- > 0)) state.skills[i]=true;
                if (skill.Parent>=0 && !state.skills[skill.Parent]) state.skills[i]=false;
                if (!state.skills[i]) continue;
                if (skill.Perk==Perk.Attribute) state.ranks[skill.Branch]++;
                else learned[(int)skill.Perk]++;
            }
            skillPan=Vector2.zero;
            skillZoom=1;
            focusSkill=0;
            dashAt=pulseAt=recoveryAt=0;
            recoil=Vector3.zero;
        }

        bool Available(int index)
        {
            var skill = Skills[index];
            return !state.skills[index] && (skill.Parent < 0 || state.skills[skill.Parent]);
        }

        bool BuyTalent(int index)
        {
            if (index < 0 || index >= Skills.Length || !Available(index)) return false;
            if (index>0 && state.points<=0) { Notice("Недостаточно очков. Изучайте досье и загружайте записи."); return false; }
            Talent skill = Skills[index];
            float oldLife=MaxHealth, oldEnergy=MaxEnergy, oldStamina=MaxStamina;
            state.skills[index] = true;
            if (index>0) state.points--;
            if (skill.Perk==Perk.Attribute) state.ranks[skill.Branch]++;
            else learned[(int)skill.Perk]++;
            health += MaxHealth-oldLife;
            stamina += MaxStamina-oldStamina;
            energy += MaxEnergy-oldEnergy;
            Sound("page",.4f);
            Notice("Изучено · " + skill.Name);
            return true;
        }

        static void Segment(Vector2 a,Vector2 b,float width,Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Vector2 v = b-a;
            int steps = Mathf.Max(1,Mathf.CeilToInt(Mathf.Max(Mathf.Abs(v.x),Mathf.Abs(v.y))));
            float size = Mathf.Max(width,1.1f);
            for(int i=0;i<=steps;i++)
            {
                Vector2 p=a+v*(i/(float)steps);
                Fill(new Rect(p.x-size*.5f,p.y-size*.5f,size,size),color);
            }
        }

    }
}
