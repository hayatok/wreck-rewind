using System;
using System.Collections;
using System.IO;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.Threading.Tasks;
#endif
using UnityEngine;
using UnityEngine.Networking;

namespace WreckRewind
{
    public sealed partial class Game
    {
        private const string DefaultMapServer="https://overpass.private.coffee/api/interpreter";
        private Coroutine mapLoading;
        private UnityWebRequest mapRequest;
        private readonly string[] sampleNames={"浅草・浅草寺周辺","アムステルダム・西教会周辺"};
        private readonly string[] sampleFiles={"asakusa","amsterdam"};
        private readonly string[] sampleCoordinates={"35.71435,139.79669","52.37488,4.88347"};
        private string lastMapInput="";
        private float nextMapRequest;
#if UNITY_WEBGL && !UNITY_EDITOR
        private const string WebUpload="/wreck-rewind-upload.osm";
        private bool webMapFileSelected;
        private CityWorld pendingMapCity;

        [DllImport("__Internal")]
        private static extern void WreckRewindChooseMapFile(string receiver);

        internal void ChooseWebMapFile()
        {
            if(phase==Phase.Map&&mapLoading==null)WreckRewindChooseMapFile(gameObject.name);
        }

        internal void ClearWebMapFile()
        {
            webMapFileSelected=false;
            screens.WebMapFilename("");
        }

        [UnityEngine.Scripting.Preserve]
        public void WebMapFileSelected(string filename)
        {
            if(phase!=Phase.Map||mapLoading!=null)return;
            webMapFileSelected=true;
            screens.WebMapFilename(filename);
        }

        [UnityEngine.Scripting.Preserve]
        public void WebMapFileError(string message)
        {
            if(phase==Phase.Map&&mapLoading==null)screens.MapProgress(message,false);
        }
#endif

        public void ShowRealMap()
        {
            CancelMapLoad();
            phase=Phase.Map;
            sound.StopEffects();
            screens.RealMap(lastMapInput);
#if UNITY_WEBGL && !UNITY_EDITOR
            ClearWebMapFile();
#endif
        }

        public void OpenSampleMap(int index)
        {
            BeginMapLoad(sampleCoordinates[index],sampleNames[index],sampleFiles[index],null);
        }

        public void OpenRealMap(string input,string localFile)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            localFile=webMapFileSelected?WebUpload:null;
#endif
            BeginMapLoad(input,null,null,localFile);
        }

        private void BeginMapLoad(string input,string name,string resource,string localFile)
        {
            if(phase!=Phase.Map||mapLoading!=null)return;
            if(!RealCity.Coordinates(input,out double lat,out double lon))
            {
                screens.MapProgress("OpenStreetMapの共有リンクか、緯度・経度を入力してください。",false);
                return;
            }
            if(resource==null)lastMapInput=input;
            screens.MapProgress(resource!=null?"収録した地図を読み込み中…":"地図を読み込み中…",true);
            mapLoading=StartCoroutine(LoadRealMap(lat,lon,name,resource,localFile?.Trim()));
        }

        private IEnumerator LoadRealMap(double lat,double lon,string name,string resource,string localFile)
        {
            yield return null;
            string xml=null;
            string failure=null;
            string coordinates=FormattableString.Invariant($"{lat:F5}_{lon:F5}.xml");
            string cache=Path.Combine(Application.persistentDataPath,"OSM","osm-v4-"+coordinates);
            string bundled=resource;
            if(bundled==null&&string.IsNullOrWhiteSpace(localFile))
                for(int index=0;index<sampleCoordinates.Length;index++)
                {
                    RealCity.Coordinates(sampleCoordinates[index],out double sampleLat,out double sampleLon);
                    if(Math.Abs(sampleLat-lat)<.000005&&Math.Abs(sampleLon-lon)<.000005)
                    {bundled=sampleFiles[index];name=sampleNames[index];break;}
                }

            if(bundled!=null)xml=Resources.Load<TextAsset>("RealCities/"+bundled)?.text;
            else if(!string.IsNullOrWhiteSpace(localFile))
            {
                localFile=localFile.Trim('"');
#if UNITY_WEBGL && !UNITY_EDITOR
                try{xml=ReadLocalXml(localFile);}
                catch(InvalidDataException error){failure=error.Message;}
#else
                var reading=Task.Run(()=>ReadLocalXml(localFile));
                while(!reading.IsCompleted)yield return null;
                if(reading.IsFaulted)failure=reading.Exception?.GetBaseException().Message;
                else xml=reading.Result;
#endif
            }
            else if(File.Exists(cache))
            {
                try{xml=ReadLocalXml(cache);}
                catch(IOException){xml=null;}
                catch(UnauthorizedAccessException){xml=null;}
            }
            bool downloaded=false;
            if(xml==null&&failure==null&&bundled==null&&string.IsNullOrWhiteSpace(localFile))
            {
                if(Time.realtimeSinceStartup<nextMapRequest)failure="地図サーバーへの再試行は少し待ってください。";
                else
                {
                    string endpoint=Environment.GetEnvironmentVariable("WRECK_REWIND_OVERPASS")??MapServer(lat,lon);
                    string query=RealCity.Query(lat,lon);
                    string url=endpoint+(endpoint.Contains("?")?"&":"?")+"data="+UnityWebRequest.EscapeURL(query);
                    screens.MapProgress("地図サーバーから約800m四方のデータを取得中…",true);
                    using(var request=UnityWebRequest.Get(url))
                    {
                        mapRequest=request;
                        request.timeout=32;
                        request.redirectLimit=3;
#if !UNITY_WEBGL || UNITY_EDITOR
                        request.SetRequestHeader("User-Agent","WreckRewindPersonalPrototype/0.4");
#endif
                        yield return request.SendWebRequest();
                        nextMapRequest=Time.realtimeSinceStartup+
                            (request.responseCode==429||request.responseCode==406?30:2.5f);
                        mapRequest=null;
                        if(request.result==UnityWebRequest.Result.Success)
                        {
                            xml=request.downloadHandler.text;
                            downloaded=true;
                        }
                        else
                        {
                            string code=request.responseCode>0?$"（HTTP {request.responseCode}）":"";
                            failure="地図サーバーに接続できませんでした"+code+"。OSMファイルや収録地からも遊べます。";
                        }
                    }
                }
            }
            if(xml==null&&bundled==null&&string.IsNullOrWhiteSpace(localFile))
            {
                for(int version=3;version>=1&&xml==null;version--)
                {
                    string oldCache=Path.Combine(Application.persistentDataPath,"OSM",$"osm-v{version}-"+coordinates);
                    if(!File.Exists(oldCache))continue;
                    try{xml=ReadLocalXml(oldCache);}
                    catch(IOException){ }
                    catch(UnauthorizedAccessException){ }
                }
            }
            if(xml==null)
            {
                Fail(failure??"地図ファイルを見つけられませんでした。");
                yield break;
            }
            screens.MapProgress("道路、建物、名所の形を読み取っています…",true);
            RealCity cityData=null;
            Exception parseError=null;
#if UNITY_WEBGL && !UNITY_EDITOR
            yield return null;
            try{cityData=RealCity.Parse(xml,lat,lon,name);}
            catch(Exception error){parseError=error;}
#else
            var parsing=Task.Run(()=>RealCity.Parse(xml,lat,lon,name));
            while(!parsing.IsCompleted)yield return null;
            if(parsing.IsFaulted)parseError=parsing.Exception?.GetBaseException();
            else cityData=parsing.Result;
#endif
            if(cityData==null)
            {
                string detail=parseError is InvalidDataException invalid?
                    invalid.Message:"地図データの形式を読み取れませんでした。";
                Fail(detail);
                yield break;
            }
            if(downloaded)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(cache));
                    File.WriteAllText(cache+".tmp",xml);
                    if(File.Exists(cache))File.Replace(cache+".tmp",cache,null);
                    else File.Move(cache+".tmp",cache);
                }
                catch(IOException){ }
                catch(UnauthorizedAccessException){ }
            }
            screens.MapProgress("街を組み立てています…",true);
            yield return null;
#if UNITY_WEBGL && !UNITY_EDITOR
            if(city.RealMap!=cityData)
            {
                pendingMapCity=new CityWorld(District.All[0],0,false,cityMaterial,lightMaterial,true,cityData,true);
                using var stages=pendingMapCity.PrepareRealTown(lightMaterial).GetEnumerator();
                while(true)
                {
                    bool more;
                    try{more=stages.MoveNext();}
                    catch(InvalidOperationException error)
                    {
                        Debug.LogException(error);
                        pendingMapCity.Dispose();
                        pendingMapCity=null;
                        Fail("この範囲を組み立てられませんでした。中心を変えてください。");
                        yield break;
                    }
                    if(!more)break;
                    yield return null;
                }
                var replacement=pendingMapCity;
                pendingMapCity=null;
                UseCity(replacement,0,0,false,true);
            }
#endif
            try
            {
                mapLoading=null;
                StartTown(cityData);
            }
            catch(InvalidOperationException error)
            {
                Debug.LogException(error);
                Fail("この範囲を組み立てられませんでした。中心を変えてください。");
            }

            void Fail(string message)
            {
                mapLoading=null;
                screens.MapProgress(message,false);
            }
        }

        private static string ReadLocalXml(string file)
        {
            var info=new FileInfo(file);
            if(!info.Exists)throw new InvalidDataException("OSMファイルが見つかりません。パスを確認してください。");
            if(info.Length>28_000_000)throw new InvalidDataException("OSMファイルが大きすぎます。約800m四方に切り出してください。");
            try{return File.ReadAllText(file);}
            catch(IOException){throw new InvalidDataException("OSMファイルを開けませんでした。");}
            catch(UnauthorizedAccessException){throw new InvalidDataException("このOSMファイルは読み取れません。");}
        }

        private static string MapServer(double lat,double lon)
        {
            if(lat>=46&&lat<=47.8&&lon>=6.2&&lon<=10.4)return "https://overpass.osm.ch/api/interpreter";
            if(lat>=0&&lat<=65&&lon>=67&&lon<=151)return "https://ovp.dresel.systems/api-as/interpreter";
            if(lat>=27&&lat<=70&&lon>=-165&&lon<=-54)return "https://ovp.dresel.systems/api-na/interpreter";
            if(lat>=37&&lat<=70&&lon>=-16&&lon<=28)return "https://ovp.dresel.systems/api/interpreter";
            return DefaultMapServer;
        }

        private void FrameRealLandmark(ref Vector3 center,ref float size)
        {
            if(!townMode||city.RealMap==null)return;
            Target tallest=null;
            float strongest=0,weight=0;
            foreach(var site in city.TownLandmarks)
            {
                if(site.Broken||site.Height<39)continue;
                float distance=Vector2.Distance(driving.Position,site.Position);
                float influence=Mathf.SmoothStep(0,1,Mathf.InverseLerp(81,24,distance));
                if(influence*site.Height<=strongest)continue;
                strongest=influence*site.Height;tallest=site;weight=influence;
            }
            if(tallest==null)return;
            center+=Vector3.up*(strongest*.245f)+CityWorld.XYZ(tallest.Position-driving.Position)*(weight*.16f);
            size+=strongest*.18f;
        }
        private void CancelMapLoad()
        {
            if(mapRequest!=null)
            {
                mapRequest.Abort();
                mapRequest.Dispose();
                mapRequest=null;
            }
            if(mapLoading!=null)StopCoroutine(mapLoading);
            mapLoading=null;
#if UNITY_WEBGL && !UNITY_EDITOR
            pendingMapCity?.Dispose();
            pendingMapCity=null;
#endif
        }
    }
}
