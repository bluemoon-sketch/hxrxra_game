using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // IMGUI copies the font when a style is constructed. Rebind existing copies only
        // when the user changes language, without resetting selections or opening a panel.
        readonly LocalizedPrint localizedPrint=new();
        Renderer rosterPrint,memoPrint;
        Texture2D inspectedPack;

        void RefreshLanguage(){
            RefreshGameTitle();
            localizedPrint.Clear();
            void Reprint(Renderer sheet,Texture2D art){
                if(!sheet||!art)return;
                var properties=new MaterialPropertyBlock();
                sheet.GetPropertyBlock(properties);
                properties.SetTexture("_BaseMap",localizedPrint.Read(art));
                sheet.SetPropertyBlock(properties);
            }
            Reprint(rosterPrint,rosterArt);
            Reprint(memoPrint,medicineMemo);
            RefreshScopeReaders();
            if(badgePrint)badgePrint.SetTexture("_BaseMap",localizedPrint.Read(badgeArt));
            if(parkPrint)parkPrint.SetTexture("_BaseMap",localizedPrint.Read(parkArt));
            if(printedMap)BindPrintedMap(printedMap);
            for(int i=0;i<inventory.Count;i++)
                if(inventory[i].view is ItemView.Map or ItemView.Badge or ItemView.ParkBadge)inventory[i]=InventoryItem(inventory[i].view);
            if(inspectingItem&&rotatingItem==ItemView.Medicine&&inspectedPack){
                badgeViewer.mainTexture=localizedPrint.Read(inspectedPack);
                badgeDirty=true;
            }
            if(inspectingItem&&rotatingItem is ItemView.ParkBadge or ItemView.Badge){
                badgeViewer.mainTexture=localizedPrint.Read(rotatingItem==ItemView.ParkBadge?parkArt:badgeArt);
                badgeDirty=true;
            }
            if(identityPrint){
                identityPrint.mainTexture=localizedPrint.Read(Resources.Load<Texture2D>("PonyeoWallet/Identity"));
                badgeDirty=true;
            }
            if(liftSign)liftSign.text=GameText.T("승강기");
            RefreshRoomSigns();
            hud.RefreshLanguage();
            flyerText=flyerHeading=null;
            var font=GameFonts.Current;
            foreach(var label in new[]{
                title,caption,menuText,hospitalName,floorStamp,titleOption,optionLabel,optionValue,optionChoice,
                promptQuestion,promptSelection,pauseLabel,controlLabel,controlHeading,controlKey,
                keyText,actionLabel,cancelLabel,itemTitle,itemBody,pickupName,pickupText,pickupHint,
                guideHeading,guideBody,mapText,choiceLabel,recordLabel,orderInk,inventoryTabLabel,
                journalInk,sheetText,trialDisplay,bossName
            })if(label!=null)label.font=font;
            // Include hidden dialogue and phone panels. Leave other canvases' fonts alone.
            foreach(var label in FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include))
                if(GameFonts.IsShared(label.font))label.font=font;
            cardStyle=endingHeading=endingName=endingThanks=null;
        }

        static string TranslateMenu(string source)=>GameText.Menu(source);
        readonly GUIContent menuMeasure=new();
        void MenuLabel(Rect area,string source,GUIStyle type,Color color,int nativeLanguage=-1){
            string tag=nativeLanguage<0?GameText.Tag:GameText.Choices[nativeLanguage].tag;
            string text=nativeLanguage<0?TranslateMenu(source):source;
            if(nativeLanguage<0&&source==text){
                OptionText(area,text,type,color);
                return;
            }
            // Styles are shared with non-menu screens. Only adjust them for this label.
            var font=type.font;
            int size=type.fontSize;
            try{
                type.font=GameFonts.For(tag);
                menuMeasure.text=text;
                float width=type.CalcSize(menuMeasure).x;
                if(width>area.width)type.fontSize=Mathf.Max(12,Mathf.FloorToInt(size*area.width/width));
                OptionText(area,text,type,color);
            }finally{
                type.fontSize=size;
                type.font=font;
            }
        }
    }
}
