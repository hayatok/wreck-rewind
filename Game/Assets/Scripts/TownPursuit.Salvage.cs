using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class TownPursuit
    {
        private sealed class StreetCache
        {
            public Transform View;
            public Vector2 Position;
            public int Parts,Expires;
        }

        private readonly StreetCache[] streetCaches=new StreetCache[24];
        private Mesh cacheMesh;
        private int collateralCaches;

        private void BuildStreetCaches(Material world)
        {
            var crate=new Forms();
            var gold=new Color32(242,173,63,255);
            crate.MoldedBox(0,.38f,0,1.26f,.69f,.96f,.085f,Steel);
            crate.MoldedBox(0,.75f,0,1.32f,.23f,1.03f,.069f,gold);
            for(int side=-1;side<=1;side+=2)
            {
                crate.Box(side*.42f,.81f,0,.135f,.18f,1.065f,ToyPalette.Cream);
                crate.Box(side*.42f,.41f,-.486f,.16f,.43f,.075f,gold);
            }
            crate.Box(0,.46f,-.501f,.32f,.20f,.06f,gold);
            cacheMesh=crate.Bake("Street salvage tote");
            for(int i=0;i<streetCaches.Length;i++)
            {
                streetCaches[i]=new StreetCache {View=Model("Street salvage",cacheMesh,world,root)};
            }
        }

        private void ClearStreetCaches()
        {
            collateralCaches=0;
            foreach(var cache in streetCaches)cache.View.gameObject.SetActive(false);
        }

        public int RegisterDemolition(Impact hit,Driving run)
        {
            if(hit.Combo==1)collateralCaches=0;
            int parts=TownOrderPlan.Salvage(hit.Target);
            if(hit.Target.Tier<=2||!Active)return parts;

            int immediate=hit.Direct?TownOrderPlan.DirectSalvage(hit.Target):Mathf.Max(1,(parts+3)/5);
            if(!hit.Direct&&collateralCaches>=3)return immediate;
            Vector2 at=hit.Position;
            if(!ClearGround(at,.18f,run.Limit))
            {
                at=hit.Target.Position;
                if(!ClearGround(at,.18f,run.Limit))return immediate;
            }
            StreetCache nearest=null,free=null,oldest=null;
            foreach(var cache in streetCaches)
            {
                if(!cache.View.gameObject.activeSelf){free??=cache;continue;}
                if((cache.Position-at).sqrMagnitude<3.1f*3.1f){nearest=cache;break;}
                if(oldest==null||cache.Expires<oldest.Expires)oldest=cache;
            }
            if(!hit.Direct)collateralCaches++;
            var slot=nearest??free??oldest;
            if(nearest==null)
            {
                slot.Position=at;
                slot.Parts=0;
            }
            slot.Parts+=parts-immediate;
            slot.Expires=run.Tick+1800;
            slot.View.position=CityWorld.XYZ(slot.Position,.17f);
            slot.View.gameObject.SetActive(true);
            return immediate;
        }

        public bool NearbyStreetCache(Vector2 player,out Vector2 at,out int parts)
        {
            float distance=46f*46f;
            at=default;
            parts=0;
            if(!Active)return false;
            foreach(var cache in streetCaches)
            {
                if(!cache.View.gameObject.activeSelf)continue;
                float gap=(cache.Position-player).sqrMagnitude;
                if(gap>=distance)continue;
                distance=gap;
                at=cache.Position;
                parts=cache.Parts;
            }
            return parts>0;
        }

        public bool NearbyRepair(Vector2 player,int tick,out Vector2 at)
        {
            at=default;
            if(!Active||Health<=0||Health*5>MaxHealth*2||tick<nextRepair)return false;
            float distance=42f*42f;
            bool found=false;
            foreach(var drop in drops)
            {
                if(!drop.Repair||!drop.View.gameObject.activeSelf||drop.Expires<=tick)continue;
                float gap=(drop.At-player).sqrMagnitude;
                if(gap>=distance)continue;
                distance=gap;
                at=drop.At;
                found=true;
            }
            return found;
        }

        private int CollectStreetCaches(Driving run,float reach)
        {
            int collected=0;
            foreach(var cache in streetCaches)
            {
                if(!cache.View.gameObject.activeSelf)continue;
                if(run.Tick>=cache.Expires){cache.View.gameObject.SetActive(false);continue;}
                Vector2 offset=cache.Position-run.Position;
                cache.View.localRotation=Quaternion.Euler(0,run.Tick*1.7f,0);
                cache.View.position=CityWorld.XYZ(cache.Position,.22f+Mathf.Sin(run.Tick*.11f)*.14f);
                if(offset.sqrMagnitude>reach*reach||!OpenPickupPath(run,offset))continue;
                collected+=cache.Parts;
                cache.View.gameObject.SetActive(false);
                effects.UnitHit(cache.Position,run.Direction,false,full:false);
            }
            return collected;
        }

        private bool OpenPickupPath(Driving run,Vector2 offset)
        {
            int steps=Mathf.CeilToInt(offset.magnitude/1.45f);
            for(int i=1;i<steps;i++)
                if(!ClearGround(run.Position+offset*(i/(float)steps),.10f,run.Limit))return false;
            return true;
        }
    }
}
