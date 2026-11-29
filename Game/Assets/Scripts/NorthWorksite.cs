using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        private GameObject northYard;

        private void BuildNorthWorksite()
        {
            northYard=new GameObject("北資材区の設備");
            northYard.transform.SetParent(Root.transform,false);
            Transform equipment=northYard.transform;
            Vector2 access=Plan.NorthAccess,forward=Plan.NorthDirection;
            Vector2 side=Driving.Rotate(forward,90);
            Vector2 entry=Plan.NorthEntry;
            Vector2 exit=new(forward.x>0?Plan.Right:Plan.Left,access.y);
            Color paint=StreetPalette.Ochre;
            Vector2 mainEnd=WorksiteEntry+WorksiteDirection*61;
            Vector2 junction=new(mainEnd.x,78);
            Vector2 nextLane=new(access.x,78);
            Vector2 across=nextLane-junction;
            if(across.sqrMagnitude>3.5f*3.5f)
            {
                DrawRoad(To(junction),To(nextLane),7.0f,true);
                RoadArrow(junction+across*.55f,across.normalized,paint);
            }
            RoadArrow(new Vector2(access.x,87),Vector2.up,paint);
            DrawRoad(To(new Vector2(access.x,Plan.Upper)),To(access),8.4f,true);
            DrawRoad(To(access),To(exit),10.2f,true);
            DrawRoad(To(exit),To(new Vector2(exit.x,Plan.Upper)),8f,true);
            Strip(To(access+forward*3),To(exit-forward*3),To(side),16f,.009f,StreetPalette.Steel*.72f);
            for(int edge=-1;edge<=1;edge+=2)
            {
                Vector2 margin=side*(6.05f*edge);
                Strip(To(access+forward*6+margin),To(exit-forward*5+margin),To(side),.14f,.048f,paint*.64f);
                for(float station=11;station<Vector2.Distance(access,exit)-5;station+=6.8f)
                {
                    Vector2 post=To(access+forward*station+margin);
                    ground.Box(post.x,.34f,post.y,.14f,.68f,.14f,StreetPalette.Steel);
                    ground.Box(post.x,.58f,post.y,.30f,.10f,.30f,paint);
                    if(Mathf.RoundToInt(station)%2==0)GroundGlow(post,3.4f);
                }
            }

            AddDirectionBoard(new Vector2(access.x+4.8f*Mathf.Sign(forward.x),Plan.Upper-3.2f),"北資材区",paint,equipment);
            RoadArrow(new Vector2(access.x,Plan.Upper+3.3f),Vector2.up,paint);
            RoadArrow(new Vector2(access.x,access.y-3.8f),Vector2.up,paint);
            for(int i=0;i<4;i++)RoadArrow(access+forward*(4.0f+i*3.2f),forward,paint);
            BuildNorthGantry(entry-forward*5.1f,forward,equipment);

            for(int i=0;i<5;i++)
            {
                Vector2 at=new(access.x+(i%2==0?.95f:-.95f),Mathf.Lerp(Plan.Upper+1.8f,access.y-3.5f,(i+1)/6f));
                NorthTarget(i%2==0?Kind.Crate:Kind.Cone,at,Vector2.up);
            }
            for(int i=0;i<3;i++)NorthTarget(Kind.Crate,access+forward*(3.7f+i*4.2f)-side*.91f,forward);

            NorthTarget(Kind.Vendor,entry,forward).FallDirection=To(forward);
            Vector2 first=entry+forward*10.8f;
            string fascia=District.Layout switch {0=>"反物倉庫",1=>"修理車庫",2=>"荷役上屋",_=>"船具倉庫"};
            for(int bay=0;bay<5;bay++)
            {
                Vector2 center=first+forward*(bay*9.4f)+side*(bay%2==0?.20f:-.20f);
                Kind kind=bay==0?Kind.Shop:bay%2==0?Kind.Block:Kind.House;
                var target=NorthTarget(kind,center,forward,new Vector2(3.15f,2.68f),bay==0?fascia:null);
                target.Worksite=2;
                target.FallDirection=To(forward);
            }

            for(int flank=-1;flank<=1;flank+=2)
            {
                Vector2 ray=Driving.Rotate(forward,Driving.SpreadAngle*flank);
                for(int bay=0;bay<2;bay++)
                {
                    Vector2 at=first+ray*(13.1f+bay*8.5f);
                    if(NorthPadOccupied(at,3.1f))break;
                    var target=NorthTarget(bay==0?Kind.Shop:Kind.House,at,ray,new Vector2(2.85f,2.45f));
                    target.Worksite=2;
                    target.FallDirection=To(ray);
                    GroundGlow(To(at-ray*2.8f),4.2f);
                }
            }
            northYard.SetActive(false);
        }

        private void BuildNorthGantry(Vector2 at,Vector2 direction,Transform parent)
        {
            var frame=new Forms();
            Color steel=StreetPalette.Steel*.86f;
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*5.88f;
                frame.Box(x,.25f,0,1.02f,.50f,.89f,StreetPalette.Pavement);
                frame.Box(x,2.45f,0,.25f,4.90f,.43f,steel);
                frame.Box(x,4.08f,-.24f,.62f,.95f,.31f,steel);
                for(int stripe=0;stripe<6;stripe++)
                    frame.Box(x,.55f+stripe*.24f,-.235f,.27f,.13f,.04f,StreetPalette.Ochre);
            }
            frame.Box(0,4.92f,0,12.18f,.41f,.67f,steel);
            frame.Box(0,4.80f,-.39f,5.15f,.71f,.13f,StreetPalette.Ink);
            for(int side=-1;side<=1;side+=2)
                frame.Box(side*3.85f,4.67f,-.32f,.73f,.13f,.33f,StreetPalette.Lamp);
            var arch=Attach("北資材区の門",frame,parent).transform;
            arch.position=XYZ(To(at));
            arch.rotation=Quaternion.Euler(0,-District.Rotation-Vector2.SignedAngle(Vector2.up,direction),0);
            Letter(arch,"北資材区",new Vector3(0,4.80f,-.468f),Quaternion.identity,.128f,StreetPalette.Ivory);
        }

        private Target NorthTarget(Kind kind,Vector2 at,Vector2 direction,Vector2? half=null,string name=null)
        {
            var target=Place(kind,at.x,at.y,Vector2.SignedAngle(Vector2.up,direction),half,name);
            target.FirstRound=3;
            target.Broken=true;
            target.Model.SetActive(false);
            return target;
        }

        private bool NorthPadOccupied(Vector2 at,float range)
        {
            Vector2 point=To(at);
            foreach(var t in Targets)
            {
                Vector2 delta=Driving.Rotate(point-t.Position,-t.Angle);
                if(Mathf.Abs(delta.x)<t.Half.x+range&&Mathf.Abs(delta.y)<t.Half.y+range)return true;
            }
            return false;
        }
    }
}
