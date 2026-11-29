using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        private enum BuildingUse { Other, House, Apartments, Office, Shop, Food, Convenience, Supermarket, Mall, Civic,
            Bakery, Pharmacy, Florist, CycleShop, Workshop, Books }

        private BuildingUse ClassifyBuilding(RealCity.Shape shape,string building)
        {
            var tags=shape.Tenant??shape.Tags;
            string shop=RealCity.Get(tags,"shop"),amenity=RealCity.Get(tags,"amenity");
            if(shop is "mall" or "department_store")return BuildingUse.Mall;
            if(shop=="supermarket")return BuildingUse.Supermarket;
            if(shop=="convenience")return BuildingUse.Convenience;
            if(amenity is "restaurant" or "cafe" or "fast_food" or "bar")return BuildingUse.Food;
            if(shop is "chemist" or "pharmacy"||amenity=="pharmacy")return BuildingUse.Pharmacy;
            if(shop=="bakery")return BuildingUse.Bakery;
            if(shop=="florist")return BuildingUse.Florist;
            if(shop=="bicycle")return BuildingUse.CycleShop;
            if(shop is "car_repair" or "motorcycle_repair" or "tyres")return BuildingUse.Workshop;
            if(shop=="books")return BuildingUse.Books;
            if(amenity=="marketplace"||building=="supermarket")return BuildingUse.Supermarket;
            if(amenity is "school" or "library"||building is "school" or "public" or "civic" or "government")
                return BuildingUse.Civic;
            if(shop is not ("" or "no" or "vacant" or "closed")||amenity=="pharmacy"||building is "retail" or "shop")return BuildingUse.Shop;
            if(building is "apartments" or "dormitory")return BuildingUse.Apartments;
            if(building is "house" or "detached" or "semidetached_house" or "terrace" or "bungalow")
                return BuildingUse.House;
            if(building is "office" or "commercial"||RealCity.Get(tags,"office")!="")return BuildingUse.Office;
            if(building is not ("yes" or "residential"))return BuildingUse.Other;
            if(building=="residential"||InsideDistrict("residential"))
                return shape.Area>165||RealCity.Number(RealCity.Get(shape.Tags,"building:levels"),0)>3?
                    BuildingUse.Apartments:BuildingUse.House;
            if(InsideDistrict("retail"))return BuildingUse.Shop;
            if(InsideDistrict("commercial")&&shape.Area>=135)return BuildingUse.Office;
            return BuildingUse.Other;

            bool InsideDistrict(string use)
            {
                foreach(var zone in RealMap.Land)
                    if(RealCity.Get(zone.Tags,"landuse")==use&&RealCity.Inside(zone.Rim,shape.Center))
                    {
                        bool excluded=false;
                        foreach(var courtyard in zone.Holes)
                            if(RealCity.Inside(courtyard,shape.Center)){excluded=true;break;}
                        if(!excluded)return true;
                    }
                return false;
            }
        }

        private static bool HasStorefront(BuildingUse use)=>use is BuildingUse.Shop or BuildingUse.Food or
            BuildingUse.Convenience or BuildingUse.Supermarket or BuildingUse.Mall or BuildingUse.Bakery or
            BuildingUse.Pharmacy or BuildingUse.Florist or BuildingUse.CycleShop or BuildingUse.Workshop or BuildingUse.Books;

        private static Color StorefrontColor(BuildingUse use,int style)=>use switch
        {
            BuildingUse.Convenience=>new Color32(56,138,110,255),
            BuildingUse.Supermarket=>new Color32(84,116,142,255),
            BuildingUse.Mall=>new Color32(141,94,107,255),
            BuildingUse.Bakery=>new Color32(173,100,57,255),
            BuildingUse.Pharmacy=>new Color32(60,133,113,255),
            BuildingUse.Florist=>new Color32(124,85,129,255),
            BuildingUse.CycleShop=>new Color32(200,111,58,255),
            BuildingUse.Workshop=>new Color32(80,104,119,255),
            BuildingUse.Books=>new Color32(119,74,61,255),
            _=>ShopColors[style%ShopColors.Length]
        };

        private string StorefrontName(RealCity.Shape shape,BuildingUse use)
        {
            string name=RealCity.Label(shape.Tenant??shape.Tags);
            if(name.Length>0)return name;
            return use switch
            {
                BuildingUse.Convenience=>RealMap.Japanese?"コンビニ":"MINI MARKET",
                BuildingUse.Supermarket=>RealMap.Japanese?"スーパーマーケット":"SUPERMARKET",
                BuildingUse.Mall=>RealMap.Japanese?"ショッピングセンター":"SHOPPING CENTRE",
                BuildingUse.Food=>RealMap.Japanese?"食堂":"CAFÉ",
                BuildingUse.Bakery=>RealMap.Japanese?"パン店":"BAKERY",
                BuildingUse.Florist=>RealMap.Japanese?"花屋":"FLOWERS",
                BuildingUse.Books=>RealMap.Japanese?"書店":"BOOKS",
                BuildingUse.Pharmacy=>RealMap.Japanese?"薬局":"PHARMACY",
                BuildingUse.CycleShop=>RealMap.Japanese?"自転車店":"CYCLES",
                BuildingUse.Workshop=>RealMap.Japanese?"整備工場":"WORKSHOP",
                _=>RealMap.Japanese?"商店":"SHOP"
            };
        }
    }
}
