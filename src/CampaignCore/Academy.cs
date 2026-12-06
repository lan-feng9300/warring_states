using System;

namespace WarringStates.CampaignCore
{
    public sealed partial class Campaign
    {
        public bool YouthHired { get; private set; }
        public bool YouthCaptured { get; private set; }
        public bool Mentoring { get; private set; }
        public int GuidanceMonths { get; private set; }
        public decimal Growth { get; private set; }
        public decimal YouthSkill => Math.Min(Academy.Potential, Academy.PupilSkill + Growth);
        public decimal VeteranSkill => Math.Max(0,Academy.VeteranSkill - Month/12 * Academy.AnnualDecline);
        public bool HasInheritedOrder => GuidanceMonths>=Academy.MonthsToLearn;
        public bool HireYouth()
        {
            var n=Nations[PlayerNation];
            if(YouthHired || YouthCaptured || n.Silver<Academy.HireCost) return false;
            Book(n,"求贤 / 青年", -Academy.HireCost);
            YouthHired=true;
            return true;
        }
        public bool GuideYouth(bool enable)
        {
            if(!YouthHired || Mentoring==enable || Academy.VeteranAge+Month/12<Academy.MentorAge) return false;
            Mentoring=enable;
            return true;
        }
        private void OnCapitalLost()
        {
            if(!YouthHired)return;
            YouthCaptured=true;
            YouthHired=false;
            Mentoring=false;
            foreach(var post in config.Officers.Keys)
                if(OfficeHolder(PlayerNation,post)=="Premier")Vacate(PlayerNation,post);
            Events.Add($"{Turn} captured {Academy.Name}");
        }
        public decimal ProjectedSkill(int fundedMonths,bool guided)
        {
            var n=Nations[PlayerNation];
            decimal rate=Academy.MonthlySkill*(1+Bonus(n,"Education"))*
                (n.Policy=="Talent"?1+config.TalentLearningBonus:1)*(guided?1.25m+Bonus(n,Landmark.Academy):1m);
            return Math.Min(Academy.Potential,YouthSkill+Math.Max(0,fundedMonths)*rate);
        }
        private void TeachMonth(Nation n)
        {
            if(!YouthHired || n.Silver<Academy.Stipend) return;
            Book(n,"青年俸禄",-Academy.Stipend);
            bool effective=Mentoring && Armies[PlayerNation+"1"].To=="" && Armies[PlayerNation+"1"].Soldiers>0;
            if(effective) GuidanceMonths++;
            Growth=ProjectedSkill(1,effective)-Academy.PupilSkill;
        }
    }
}
