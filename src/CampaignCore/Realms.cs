using System;
using System.Collections.Generic;
using System.Linq;

namespace WarringStates.CampaignCore
{
    public sealed class RealmScenario
    {
        public MinorDoctrine MinorDoctrine {get;set;}=new MinorDoctrine();
        public NationStart[] Nations {get;set;}=Array.Empty<NationStart>();
        public CityStart[] Cities {get;set;}=Array.Empty<CityStart>();
        public string[][] Alliances {get;set;}=Array.Empty<string[]>();
        public string[][] Roads {get;set;}=Array.Empty<string[]>();
        public void Apply(CampaignConfig config)
        {
            config.MinorDoctrine=MinorDoctrine;
            config.Nations=Nations;
            config.Cities=Cities;
            config.Roads=Roads;
            config.Alliances=Alliances;
            config.RoadDurations.Clear();
        }
    }
    public sealed partial class Campaign
    {
        public IEnumerable<Nation> ActiveNations=>Nations.Values.Where(n=>!n.IsEliminated);
        public IEnumerable<string> ForeignCandidates(string nation)=>ActiveNations.Where(n=>n.Id!=nation && !Nations[nation].IsEliminated).Select(n=>n.Id);
        public List<(string former,string victor)> Eliminations {get;}=new List<(string,string)>();
        public bool SimulateAnnexation(string victor,string site)
        {
            if(!Nations.TryGetValue(victor,out var nation)||nation.IsEliminated||
               !Cities.TryGetValue(site,out var city)||city.Owner==victor)return false;
            TransferCity(city,victor);
            Audit();
            return true;
        }
        private void TransferCity(City city,string victor)
        {
            var former=city.Owner;
            if(former==PlayerNation && city.Site.Id==Nations[PlayerNation].CapitalCityId)OnCapitalLost();
            Sack(city);
            city.Owner=victor;
            city.PacifyLeft=R.PacifyMonths;
            var refuge=Cities.Values.FirstOrDefault(c=>c.Owner==former);
            foreach(var army in Armies.Values.Where(a=>a.Nation==former && (refuge==null || a.At==city.Site.Id && a.To=="")))
            {
                CancelMove(army);
                if(refuge!=null)army.At=refuge.Site.Id;
                else {city.People+=army.Soldiers;army.Soldiers=0;}
            }
            if(Nations[former].CapitalCityId==city.Site.Id)
                Nations[former].CapitalCityId=refuge?.Site.Id??"";
            if(refuge!=null)return;
            var lost=Nations[former];
            lost.IsEliminated=true;
            city.People+=lost.Dispersed+lost.Prisoners;
            lost.Dispersed=lost.Prisoners=0;
            foreach(var injury in Injuries.Where(i=>Armies[i.Army].Nation==former).ToArray()){
                city.People+=injury.Count;Injuries.Remove(injury);
            }
            Eliminations.Add((former,victor));
            Events.Add($"{Turn} eliminated {former} {victor}");
        }
    }
}
