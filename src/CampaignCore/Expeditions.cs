using System;
using System.Collections.Generic;
using System.Linq;

namespace WarringStates.CampaignCore
{
    public sealed partial class Campaign
    {
        private readonly Dictionary<string,Queue<string>> itineraries=new Dictionary<string,Queue<string>>();
        public string[] RouteTo(string armyId,string destination)
        {
            var a=Armies[armyId];
            if(a.To!="" || a.Soldiers<=0 || a.At==destination || AtPeace(a.Nation,Cities[destination].Owner))return Array.Empty<string>();
            var via=new Dictionary<string,string>{{a.At,""}};
            var queue=new Queue<string>();queue.Enqueue(a.At);
            while(queue.Count>0){
                string origin=queue.Dequeue();
                foreach(var next in Neighbors(origin)){
                    if(via.ContainsKey(next))continue;
                    if(next!=destination && Cities[next].Owner!=a.Nation)continue;
                    via.Add(next,origin);
                    if(next==destination){
                        var path=new List<string>();
                        for(string step=next;step!=a.At;step=via[step])path.Add(step);
                        path.Reverse();return path.ToArray();
                    }
                    queue.Enqueue(next);
                }
            }
            return Array.Empty<string>();
        }
        public bool Dispatch(string armyId,string destination)
        {
            var path=RouteTo(armyId,destination);
            if(path.Length==0 || !March(armyId,path[0]))return false;
            itineraries.Remove(armyId);
            if(path.Length>1)itineraries[armyId]=new Queue<string>(path);
            return true;
        }
        private void ContinueExpeditions()
        {
            foreach(var id in itineraries.Keys.ToArray()){
                var a=Armies[id];var route=itineraries[id];
                if(a.To!="")continue;
                if(a.At!=route.Dequeue()){itineraries.Remove(id);continue;}
                if((route.Count>1 && Cities[route.Peek()].Owner!=a.Nation) || !March(id,route.Peek())){
                    itineraries.Remove(id);continue;
                }
                if(route.Count==1)itineraries.Remove(id);
            }
        }
    }
}
