using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace WreckRewind
{
    internal sealed partial class Screens
    {
        private Text mapProgress,townMapTitle;
        private readonly List<Selectable> mapControls=new();
        private RectTransform importedMap;
        private readonly List<Image> importedLandmarkIcons=new();
#if UNITY_WEBGL && !UNITY_EDITOR
        private Text webMapFileButton;
#endif

        public void RealMap(string previous)
        {
            ResetMenu(new Color32(11,15,20,235));
            hudLayer.gameObject.SetActive(false);
            mapControls.Clear();
            var back=ActionButton(screen,"タイトルに戻る","",1534,58,283,52,()=>game.ShowMain(),Cream,
                chevron:false);
            back.fontSize=24;
            KeyLegend((RectTransform)back.transform.parent,"Esc",216,6,54,40,SignalYellow);
            var sheet=PaperSheet(screen,"Dispatch order",98,94,904,870);
            Block(sheet,"Dispatch heading rule",53,61,84,4,PaperInk);
            Label(sheet,"出動地点",48,68,800,122,94,PaperInk).fontStyle=FontStyle.Bold;
            Label(sheet,"OpenStreetMapの共有リンク または 緯度・経度",54,233,780,43,25,PaperInk).fontStyle=FontStyle.Bold;
            var coordinates=MapField(sheet,"47.37136, 8.54219",previous,54,284,796);
            Label(sheet,"指定した地点を中心に約800m四方を生成します。",55,355,788,44,22,PaperNote);
#if UNITY_WEBGL && !UNITY_EDITOR
            Label(sheet,"OSMファイル（任意）",54,452,796,43,25,PaperInk).fontStyle=FontStyle.Bold;
            webMapFileButton=ActionButton(sheet,"ファイルを選ぶ","",54,506,615,67,game.ChooseWebMapFile,paper:true,chevron:false);
            webMapFileButton.resizeTextForBestFit=true;
            webMapFileButton.resizeTextMinSize=17;
            webMapFileButton.resizeTextMaxSize=27;
            mapControls.Add(webMapFileButton.GetComponentInParent<Button>());
            var clear=ActionButton(sheet,"取り消す","",687,506,163,67,game.ClearWebMapFile,paper:true,chevron:false);
            mapControls.Add(clear.GetComponentInParent<Button>());
            InputField file=null;
#else
            Label(sheet,"OSMファイルのパス（任意）",54,452,796,43,25,PaperInk).fontStyle=FontStyle.Bold;
            var file=MapField(sheet,@"C:\Maps\city.osm","",54,506,796);
#endif
            Label(sheet,"ファイルを使う場合も中心の座標を入力してください。",55,578,790,43,22,PaperNote);
            var generate=ActionButton(sheet,"街を生成して走る","",54,681,796,83,
                ()=>game.OpenRealMap(coordinates.text,file?.text),active:true,paper:true);
            mapControls.Add(generate.GetComponentInParent<Button>());
            mapProgress=Label(sheet,"",56,782,792,65,23,PaperInk);
            mapProgress.horizontalOverflow=HorizontalWrapMode.Wrap;

            Label(screen,"収録地",1093,171,498,66,48,Cream).fontStyle=FontStyle.Bold;
            Label(screen,"オフラインで出動できます。",1097,245,703,43,23,Muted);
            var tokyo=DispatchSample("浅草","浅草寺・雷門", "asakusa",321,()=>game.OpenSampleMap(0));
            DispatchSample("アムステルダム","西教会・運河","amsterdam",566,()=>game.OpenSampleMap(1));
            ActionButton(screen,"地図データのライセンス","",1095,892,721,56,
                ()=>Application.OpenURL("https://www.openstreetmap.org/copyright")).fontSize=24;
            Label(screen,"© OpenStreetMap contributors ／ ODbL",1097,975,721,35,17,Cream);
            Focus(tokyo);
        }

        private Text DispatchSample(string title,string area,string chart,float y,System.Action open)
        {
            var label=ActionButton(screen,title,"",1096,y,718,214,open,Cream,contentInset:17,chevron:false);
            var row=(RectTransform)label.transform.parent;
            label.rectTransform.anchoredPosition=new Vector2(17,-45);
            label.rectTransform.sizeDelta=new Vector2(381,53);
            label.fontSize=title.Length>6?35:49;
            Label(row,area,18,120,316,42,22,Muted);
            var image=Pin(row,"Survey print",368,13,326,188).gameObject.AddComponent<RawImage>();
            image.texture=Resources.Load<Texture2D>("Dispatch/"+chart);
            image.raycastTarget=false;
            mapControls.Add(row.GetComponent<Button>());
            return label;
        }

        public void MapProgress(string message,bool busy)
        {
            foreach(var control in mapControls)if(control!=null)control.interactable=!busy;
            if(mapProgress!=null)mapProgress.text=message;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        internal void WebMapFilename(string filename)
        {
            if(webMapFileButton!=null)webMapFileButton.text=filename.Length==0?"ファイルを選ぶ":filename;
            MapProgress(filename.Length==0?"":"OSMファイルを選択しました。中心座標を入力して出動します。",false);
        }
#endif

        private InputField MapField(RectTransform sheet,string placeholder,string value,float x,float y,float width)
        {
            var box=Block(sheet,"Map input",x,y,width,67,new Color32(247,237,211,255));
            Block(box.rectTransform,"Input underline",0,64,width,3,PaperInk);
            box.raycastTarget=true;
            var control=box.gameObject.AddComponent<InputField>();
            var text=Label(box.rectTransform,value,15,0,width-36,64,28,PaperInk);
            var hint=Label(box.rectTransform,placeholder,15,0,width-36,64,26,PaperNote);
            text.horizontalOverflow=HorizontalWrapMode.Overflow;
            control.targetGraphic=box;control.textComponent=text;control.placeholder=hint;
            control.text=value;control.caretColor=PaperInk;control.characterLimit=1800;
            mapControls.Add(control);
            return control;
        }
    }
}
