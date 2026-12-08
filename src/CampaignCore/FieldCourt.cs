using System;
using System.Collections.Generic;
using System.Linq;

namespace WarringStates.CampaignCore
{
    public sealed class FieldCourtRules
    {
        public Dictionary<string,int> MainSpecialties { get; set; } = new Dictionary<string,int>();
        public int AlternateOffset, VeteranHeadroom, AlternateHeadroom;
        public decimal FormationPerSkill, RatingGrowth, SpecialtyGrowth, SigningBase, SigningPerSkill;

        public int BaseWillingness, FallenNationBonus, OfferBonus, CommandPromiseBonus, RequiredWillingness;

        internal void Validate()
        {
            if(MainSpecialties.Values.Any(unit=>unit<0 || unit>3) || AlternateOffset<0 || AlternateOffset>3 ||
                VeteranHeadroom<0 || AlternateHeadroom<0 || FormationPerSkill<0 || RatingGrowth<0 ||
                SpecialtyGrowth<0 || SigningBase<0 || SigningPerSkill<0 || BaseWillingness<0 || FallenNationBonus<0 || OfferBonus<0 || CommandPromiseBonus<0 || RequiredWillingness>100 || RequiredWillingness<0)
                throw new ArgumentException("Invalid field court rules");
        }
    }

    public sealed class CareerMoment
    {
        public string Kind { get; set; } = "";
        public string Nation { get; set; } = "";
        public string Detail { get; set; } = "";
        public int Turn { get; set; }
    }

    public sealed class General
    {
        public string Key { get; internal set; } = "";
        public string Name { get; internal set; } = "";
        public string Origin { get; internal set; } = "";
        public string Role { get; internal set; } = "";
        public string Nation { get; internal set; } = "";
        public string HeldBy { get; internal set; } = "";
        public int Specialty { get; internal set; }
        public decimal Skill { get; internal set; }
        public decimal Potential { get; internal set; }
        public int Battles { get; internal set; }
        public string LastBattle { get; internal set; } = "";
        public List<CareerMoment> Milestones { get; } = new List<CareerMoment>();
        private static readonly decimal[] StarThresholds={20,40,52,65,80,92};
        public static decimal? NextStar(decimal skill)
        {
            foreach(decimal threshold in StarThresholds)if(skill<threshold)return threshold;
            return null;
        }
        public static int Stars(decimal skill)=>1+StarThresholds.Count(t=>skill>=t);

        internal void Remember(string kind,int turn,string detail,bool once=false)
        {
            if(once && Milestones.Any(m=>m.Kind==kind && m.Nation==Nation))return;
            Milestones.Add(new CareerMoment{Kind=kind,Nation=Nation,Turn=turn,Detail=detail});
        }
    }

    public sealed class CommanderDeeds
    {
        public decimal Rating, Impact;
        public int SpecialtyHighlights;
        public bool Captured;
        internal void Validate(bool lost,int prisoners)
        {
            if(Rating<0 || Rating>10 || Impact<0 || SpecialtyHighlights<0 || (Captured && (!lost || prisoners==0)))
                throw new ArgumentException("Invalid commander debrief");
        }
    }

    public sealed partial class Campaign
    {
        private readonly Dictionary<string,General> generals=new Dictionary<string,General>();
        public IEnumerable<General> Generals => generals.Values;
        public General? GeneralFor(Army army) => generals.TryGetValue(army.CommanderKey,out var g)?g:null;
        public General? FindGeneral(string key) => generals.TryGetValue(key,out var g)?g:null;
        private static readonly string[] Doctrines={"枪阵拒马","盾墙压阵","弓阵齐射","骑兵破阵"};
        public static string Doctrine(int unit) => Doctrines[unit];

        private void RegisterGeneral(string nation,StartingTalent person)
        {
            if(!config.FieldCourt.MainSpecialties.TryGetValue(nation,out int unit))return;
            bool commander=person.Id=="Commander";
            if(!commander && person.Id!="Military")return;
            var rules=config.FieldCourt;
            var g=new General{Key=nation+"/"+person.Id, Name=person.Name, Origin=nation, Nation=nation, Role=person.Id,
                Specialty=commander?unit:(unit+rules.AlternateOffset)%4, Skill=person.Skill,
                Potential=Math.Min(100,person.Skill+(commander?rules.VeteranHeadroom:rules.AlternateHeadroom))};
            generals.Add(g.Key,g);
            if(commander)Armies[nation+"1"].CommanderKey=g.Key;
        }

        public decimal FormationBonus(General g) => decimal.Round(g.Skill*config.FieldCourt.FormationPerSkill,2);
        public decimal SigningPrice(General g) => decimal.Ceiling(config.FieldCourt.SigningBase+g.Skill*config.FieldCourt.SigningPerSkill);

        public bool CanAppointGeneral(string armyId,string key)
        {
            if(!Armies.TryGetValue(armyId,out var army) || army.Nation!=PlayerNation || army.To!="" ||
                army.CommanderKey==key || Nations[army.Nation].IsEliminated || !generals.TryGetValue(key,out var g) ||
                g.HeldBy!="" || g.Nation!=army.Nation)return false;
            return !Armies.Values.Any(a=>a.CommanderKey==key && a.To!="");
        }

        public bool AppointGeneral(string armyId,string key)
        {
            if(!CanAppointGeneral(armyId,key))return false;
            var army=Armies[armyId];
            var g=generals[key];
            var previous=Armies.Values.FirstOrDefault(a=>a.CommanderKey==key);
            if(previous!=null){
                previous.CommanderKey=army.CommanderKey;
                previous.Commander=army.Commander;
            }
            if(g.Origin==army.Nation){
                var posts=Nations[army.Nation].Posts;
                foreach(var post in posts.Where(p=>p.Value==g.Role).Select(p=>p.Key).ToArray())posts.Remove(post);
            }
            army.CommanderKey=key;army.Commander=g.Name;
            return true;
        }

        public int RequiredWillingness => config.FieldCourt.RequiredWillingness;
        public int Willingness(General g,bool generous,bool commission)
        {
            var r=config.FieldCourt;
            return Math.Min(100,r.BaseWillingness+(Nations[g.Nation].IsEliminated?r.FallenNationBonus:0)
                +(generous?2:1)*r.OfferBonus+(commission?r.CommandPromiseBonus:0));
        }
        public decimal OfferPrice(General g,bool generous) => SigningPrice(g)*(generous?2:1);
        public bool ReleaseGeneral(string key)
        {
            if(!generals.TryGetValue(key,out var g) || g.HeldBy!=PlayerNation)return false;
            g.HeldBy="";
            g.Remember("release",Turn,"礼遇放归");
            Events.Add($"礼遇放归　{g.Name}");
            return true;
        }
        public bool NegotiateGeneral(string key,bool generous=false,bool commission=false)
        {
            if(!generals.TryGetValue(key,out var g) || g.HeldBy=="" ||
               (g.HeldBy!=PlayerNation && g.Nation!=PlayerNation))return false;
            bool ransom=g.Nation==PlayerNation;
            var army=Armies[PlayerNation+"1"];
            if(ransom && (generous || commission))return false;
            if(!ransom && (Willingness(g,generous,commission)<RequiredWillingness || (commission && army.To!="")))return false;
            var nation=Nations[PlayerNation];
            decimal price=OfferPrice(g,generous);
            if(nation.IsEliminated || nation.Silver<price)return false;
            Book(nation,(ransom?"赎回 / ":"招降 / ")+g.Name,-price);
            if(ransom)Book(Nations[g.HeldBy],"赎金 / "+g.Name,price);
            g.HeldBy="";g.Nation=PlayerNation;
            g.Remember(ransom?"ransom":"join",Turn,ransom?"赎回归队":"归附"+NationsName(PlayerNation));
            if(commission)AppointGeneral(army.Id,g.Key);
            return true;
        }

        private string NationsName(string nation) => config.Nations.First(n=>n.Id==nation).Name;
        public (decimal rating,decimal specialty) GrowthParts(General g,CommanderDeeds deeds)
        {
            if(deeds.Impact<=0)return (0,0);
            var rules=config.FieldCourt;
            decimal room=g.Potential-g.Skill;
            decimal raw=deeds.Rating*rules.RatingGrowth;
            decimal total=Math.Min(room,decimal.Round(raw+(deeds.SpecialtyHighlights>0?rules.SpecialtyGrowth:0),2));
            decimal rating=Math.Min(total,decimal.Round(raw,2));
            return (rating,total-rating);
        }
        public decimal FieldGrowth(General g,CommanderDeeds deeds)
        {
            var parts=GrowthParts(g,deeds);
            return parts.rating+parts.specialty;
        }

        private void PostDeeds(Army army,Army other,CommanderDeeds? deeds,string site)
        {
            var g=GeneralFor(army);
            if(g==null || deeds==null)return;
            decimal gain=FieldGrowth(g,deeds);
            g.Skill+=gain;g.Battles++;
            g.LastBattle=$"{site} · 评分 {deeds.Rating:0.##}，{Doctrine(g.Specialty)} {deeds.SpecialtyHighlights} 次，统军 +{gain:0.##}";
            if(g.Battles==1 || g.Milestones.Any(m=>m.Kind=="join" && m.Nation==g.Nation))
                g.Remember("debut",Turn,site+" · 首次为"+NationsName(army.Nation)+"领兵",true);
            if(deeds.SpecialtyHighlights>0)
                g.Remember("highlight",Turn,$"{site} · 所部{Doctrine(g.Specialty)} {deeds.SpecialtyHighlights} 次",true);
            if(deeds.Captured){
                g.Remember("capture",Turn,site+" · 被"+NationsName(other.Nation)+"军俘获");
                g.HeldBy=other.Nation;
                army.CommanderKey=army.Commander="";
                g.LastBattle+="，被俘";
            }
            Events.Add(g.Name+"　"+g.LastBattle);
        }
    }
}
