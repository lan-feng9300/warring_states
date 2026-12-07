using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WarringStates.BattleCore;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    public sealed class FieldDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action<Vector2> Begin, Move, End;
        public void OnBeginDrag(PointerEventData e){e.eligibleForClick=false;Begin?.Invoke(e.position);}
        public void OnDrag(PointerEventData e)=>Move?.Invoke(e.position);
        public void OnEndDrag(PointerEventData e)=>End?.Invoke(e.position);
    }

    public sealed partial class Theatre
    {
        bool preparing;
        ArmyFormation chosenShape;
        int chosenCard;
        RectTransform deploymentPanel,headingHandle;
        RectTransform[,] cells=new RectTransform[6,4];
        Text[] cards,shapeButtons;
        Text stockText,shapeNote,deployMessage,headingText,startStatus;
        SquadFixture[] draft;
        MusterStock stock;
        static readonly string[] TroopNames={"枪","盾","弓","骑"};
        static readonly string[] ShapeNames={"","锋矢阵","鹤翼阵","方圆阵"};
        string ShapeEffect(){
            var t=rules.Tactics;
            string Change(decimal v)=>(v-1).ToString("+0%;−0%;0%");
            return chosenShape switch {
                ArmyFormation.Arrowhead=>$"全军攻击 {Change(t.ArrowAttack)}　侧后受击 {Change(t.ArrowExposedLoss)}",
                ArmyFormation.CraneWing=>$"两翼攻击 {Change(t.WingAttack)}　中路防御 {Change(t.CenterDefense)}",
                ArmyFormation.Ring=>$"全军防御 {Change(t.RingDefense)}　移动速度 {Change(t.RingSpeed)}",
                _=>"请选择阵法，再调整队列"
            };
        }
        string Troop(SquadFixture s)=>s.Id==(string)data["HanBattery"]?"砲队":TroopNames[(int)s.Unit]+"兵";
        static string Zone(int col,int row)=>row==0?"后备":row==3?"前军":col==0||col==5?"侧翼":"中军";
        bool IsReserveCell(SquadFixture s)=>s.Row==0 && s.Id!=(string)data["HanBattery"];
        void OpenDeployment(){
            if(started||preparing)return;
            preparing=true;briefPanel.SetActive(false);
            draft=input.Player.Squads;stock=input.Player.Stock;
            deploymentPanel=Place("战前布阵",canvas,0,0,1440,900);var p=deploymentPanel;
            var ink=C("27332e");var gold=C("dfbd80");var cream=C("f8e9cb");
            var head=Panel("阵法选择",p,0,0,1440,100,ink);
            Label(head,"战前布阵",24,13,195,60,34,cream,true);
            shapeButtons=new Text[4];
            for(int i=1;i<=3;i++){var shape=(ArmyFormation)i;shapeButtons[i]=Button(head,ShapeNames[i],220+i*124-124,17,114,48,()=>SelectShape(shape));}
            shapeNote=Label(head,"",612,12,405,60,20,gold);
            startStatus=Label(head,"",1015,10,194,72,19,cream,false,TextAnchor.MiddleCenter);
            Button(head,"鸣鼓开战",1218,21,190,50,Begin,true);
            var detail=Place("阵位微调",p,0,0,1440,900);
            Text toggle=null;
            toggle=Button(p,"微调阵位",24,112,150,44,()=>{
                detail.gameObject.SetActive(!detail.gameObject.activeSelf);
                toggle.text=detail.gameObject.activeSelf?"收起微调":"微调阵位";
            });
            var board=Panel("编制与库存",detail,1004,112,404,274,ink);
            var jade=C("a6d4c7");
            Panel("卷边",board,0,0,404,3,jade);
            Label(board,"我方 · "+Friendly+"军兵籍",18,8,368,40,25,cream,true);
            for(int i=0;i<IntelNames.Length;i++){
                int x=12+i*76;
                Label(board,IntelNames[i],x,52,74,27,18,cream,false,TextAnchor.MiddleCenter);
                ownNumbers[i]=Label(board,"",x,79,74,33,21,jade,false,TextAnchor.MiddleCenter);
            }
            Panel("分隔",board,18,118,368,1,C("586052"));
            stockText=Label(board,"",20,123,365,88,19,cream);
            Button(board,"减编",20,218,100,42,()=>ResizeCard(-1));Button(board,"增编",129,218,100,42,()=>ResizeCard(1));
            Button(board,"投入后备",237,218,146,42,()=>SendBack());
            BuildIntelPanel(detail,false);
            var tray=Panel("编队牌",detail,0,755,1440,145,ink);
            deployMessage=Label(tray,"拖动兵牌至阵位，拖动金色箭头设置朝向。",25,5,667,37,17,gold);
            selectedDoctrine=Label(tray,"",676,5,734,37,19,cream,false,TextAnchor.MiddleRight);
            cards=new Text[draft.Length];
            for(int i=0;i<draft.Length;i++){
                int index=i;
                var t=Button(tray,"",18+i*176,50,161,72,()=>SelectCard(index));cards[i]=t;
                var d=t.transform.parent.gameObject.AddComponent<FieldDrag>();
                d.Begin=_=>SelectCard(index);d.End=screen=>Drop(index,screen);
            }
            for(int row=0;row<4;row++)for(int col=0;col<6;col++){
                int c=col,r=row;
                var t=Button(detail,Zone(col,row),0,0,57,27,()=>PlaceCard(chosenCard,c,r));
                t.fontSize=14;cells[col,row]=(RectTransform)t.transform.parent;
            }
            var pointer=Button(detail,"➜",0,0,54,36,()=>Turn((draft[chosenCard].FacingOctant+1)%8),true);
            headingText=pointer;headingHandle=(RectTransform)pointer.transform.parent;
            headingText.rectTransform.pivot=new Vector2(.5f,.5f);
            headingText.rectTransform.anchoredPosition=new Vector2(27,-18);
            headingHandle.GetComponent<Image>().color=C("ad8343");
            var drag=headingHandle.gameObject.AddComponent<FieldDrag>();
            drag.Move=DragFacing;drag.End=DragFacing;
            detail.gameObject.SetActive(false);
            toggle.transform.parent.SetAsLastSibling();
            head.SetAsLastSibling();
            SelectShape(ArmyFormation.CraneWing);
        }
        void SelectShape(ArmyFormation shape){
            var arrangement=data["ShapeDeployments"][shape.ToString()];
            for(int i=0;i<draft.Length;i++){
                draft[i].Column=(int)arrangement[i][0];draft[i].Row=(int)arrangement[i][1];draft[i].FacingOctant=0;
            }
            chosenShape=shape;RefreshDeployment();
            deployMessage.text="阵位已展开，可拖动底部兵牌微调，或点兵牌再点阵位。";
        }
        void SelectCard(int index){chosenCard=index;RefreshDeployment();}
        void ResizeCard(int direction){
            var s=draft[chosenCard];int old=s.Soldiers;
            int available=stock.Available[(int)s.Unit]-draft.Where(u=>u.Unit==s.Unit).Sum(u=>u.Soldiers);
            int room=Math.Min(stock.Limit-draft.Sum(u=>u.Soldiers),available);
            int step=(int)data["MusterStep"];
            s.Soldiers+=direction>0?Math.Max(0,Math.Min(room,step)):-Math.Min(old,step);
            RefreshDeployment();
            deployMessage.text=old==s.Soldiers?"已到征调或兵种库存上限；可先减编其他编队。":$"{Troop(s)}调整为 {s.Soldiers} 人";
        }
        void SendBack(){
            for(int col=0;col<6;col++)if(!draft.Any(s=>s.Column==col&&s.Row==0)){PlaceCard(chosenCard,col,0);return;}
        }
        void PlaceCard(int index,int col,int row){
            var a=draft[index];var b=draft.FirstOrDefault(s=>s!=a&&s.Column==col&&s.Row==row);
            int oldC=a.Column,oldR=a.Row;a.Column=col;a.Row=row;
            if(b!=null){b.Column=oldC;b.Row=oldR;}
            if(draft.Count(s=>s.Soldiers>0&&IsReserveCell(s))>rules.Deployment.MaxReserves ||
                draft.Any(s=>s.Id==(string)data["HanBattery"] && s.Row>1)){
                a.Column=oldC;a.Row=oldR;if(b!=null){b.Column=col;b.Row=row;}
                deployMessage.text="后备最多两队；投石车须部署在后两排。";return;
            }
            chosenCard=index;RefreshDeployment();deployMessage.text=$"{Troop(a)}已调至{Zone(col,row)}";
        }
        Vector2 LocalPoint(Vector2 screen){
            RectTransformUtility.ScreenPointToLocalPointInRectangle(deploymentPanel,screen,null,out var pt);return pt;
        }
        Vector2 At(int col,int row){
            var d=rules.Deployment;
            return LocalPoint(eye.WorldToScreenPoint(FieldPoint((float)((col+.5m)*d.Cell),(float)(d.RearInset+row*d.Cell))));
        }
        void Drop(int index,Vector2 screen){
            var pt=LocalPoint(screen);float best=48;int c=-1,r=-1;
            for(int i=0;i<6;i++)for(int j=0;j<4;j++){float dist=Vector2.Distance(At(i,j),pt);if(dist<best){best=dist;c=i;r=j;}}
            if(c>=0)PlaceCard(index,c,r);else deployMessage.text="请把兵牌放在我方阵位上。";
        }
        void Turn(int octant){draft[chosenCard].FacingOctant=octant;RefreshDeployment();}
        void DragFacing(Vector2 screen){
            var s=draft[chosenCard];var origin=At(s.Column,s.Row);var delta=LocalPoint(screen)-origin;
            if(delta.magnitude<10)return;
            int best=0;float dot=-2;
            for(int i=0;i<8;i++){float a=i*Mathf.PI/4;var dir=GroundOffset(Mathf.Cos(a),Mathf.Sin(a)).normalized;
                var d=Vector2.Dot(dir,delta.normalized);if(d>dot){dot=d;best=i;}}
            Turn(best);
        }
        void PositionCells(){
            for(int c=0;c<6;c++)for(int r=0;r<4;r++)cells[c,r].anchoredPosition=At(c,r)+new Vector2(-28,12);
            var s=draft[chosenCard];float angle=s.FacingOctant*Mathf.PI/4;var forward=GroundOffset(Mathf.Cos(angle),Mathf.Sin(angle)).normalized;
            headingHandle.anchoredPosition=At(s.Column,s.Row)+forward*48+new Vector2(-27,18);
            headingText.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(forward.y,forward.x)*Mathf.Rad2Deg);
        }
        void RefreshDeployment(){
            var s=draft[chosenCard];shapeNote.text=ShapeEffect();
            for(int i=1;i<=3;i++){
                bool selected=(int)chosenShape==i;
                shapeButtons[i].color=selected?C("ffe395"):C("d0cbb7");
                shapeButtons[i].transform.parent.GetComponent<Image>().color=selected?C("795436"):C("3b443c");
            }
            string blocked=StartBlocker();
            startStatus.text=blocked??("出战阵法 · "+ShapeNames[(int)chosenShape]);
            startStatus.color=blocked==null?C("f8e9cb"):C("ffbd91");
            for(int i=0;i<draft.Length;i++){var t=draft[i];cards[i].text=Troop(t)+"   "+t.Soldiers+"\n"+Zone(t.Column,t.Row);
                cards[i].transform.parent.GetComponent<Image>().color=i==chosenCard?C("825036"):C("394b43");
                var band=bands[t.Id];band.Preview(t.FacingOctant,t.Soldiers);band.Position=band.From=band.Destination=FieldPoint((float)((t.Column+.5m)*rules.Deployment.Cell),(float)(rules.Deployment.RearInset+t.Row*rules.Deployment.Cell));
                band.Root.transform.position=band.Position;
            }
            int total=draft.Sum(u=>u.Soldiers);
            RefreshIntel(ScoutedCounts(),MusterCounts(draft,input.Player.BatteryCrewId),false);
            selectedDoctrine.text=Doctrine(Category(s.Id,s.Unit,input.Player.BatteryCrewId));
            int same=draft.Where(u=>u.Unit==s.Unit).Sum(u=>u.Soldiers);
            stockText.text=$"出战 {draft.Sum(u=>u.Soldiers):N0} / {stock.Limit:N0}\n"+string.Join("　",Enumerable.Range(0,4).Select(i=>TroopNames[i]+"余"+(stock.Available[i]-draft.Where(u=>(int)u.Unit==i).Sum(u=>u.Soldiers))))+$"\n选中：{Troop(s)}　{s.Soldiers} 人　同兵种占比 {(total==0?0:100m*same/total):0}%";
            PositionCells();
        }
        string StartBlocker(){
            if(chosenShape==ArmyFormation.None)return "请先选择阵法";
            if(!draft.Any(s=>s.Soldiers>0))return "请至少编入一队";
            if(!stock.Allows(draft))return "编制超过兵籍上限";
            if(!draft.Any(s=>s.Soldiers>0&&!IsReserveCell(s)))return "请部署一支首发编队";
            return null;
        }
        bool LockDeployment(){
            if(!preparing){OpenDeployment();return false;}
            var reason=StartBlocker();
            if(reason!=null){deployMessage.text=startStatus.text=reason;return false;}
            var force=draft.Where(s=>s.Soldiers>0).ToArray();
            foreach(var s in force)s.Role=IsReserveCell(s)?SquadRole.Reserve:SquadRole.Frontline;
            input.Player.Squads=force;input.Player.Shape=chosenShape;
            if(!force.Any(s=>s.Id==input.Player.CommanderGuardId))input.Player.CommanderGuardId=null;
            if(!force.Any(s=>s.Id==input.Player.BatteryCrewId))input.Player.BatteryCrewId=null;
            input.CommandBattle=true;sim=new FieldBattleSimulation(rules,input);
            foreach(var id in bands.Keys.Where(id=>sim.Squads.All(s=>s.Id!=id)).ToArray()){bands[id].Root.SetActive(false);bands.Remove(id);}
            BindSimulation();
            BuildIntelPanel((RectTransform)hud.transform,true);
            Button(intelPanel,"收起",305,10,80,37,ToggleIntel);
            intelPanel.gameObject.SetActive(false);
            deploymentPanel.gameObject.SetActive(false);preparing=false;return true;
        }
        void BindSimulation(){
            foreach(var s in sim.Squads){bands[s.Id].Bind(s);strength[s.Id]=s.Soldiers;}
        }
    }
}
