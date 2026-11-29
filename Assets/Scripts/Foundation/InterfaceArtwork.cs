using System;
using UnityEngine;
using UnityEngine.UI;

namespace JuanCapi
{
    public sealed partial class GameInterface
    {
        private Text goldCount,scrapCount,clockCount,provisionCount;
        private Text inventoryKeyLabel,pauseKeyLabel,emotesButtonLabel;
        private const string ConcentrarAction = "Concentrar"; // Acción de curación y enfoque estilo Hollow Knight
        private const string ConsumableAction = "Consumible"; // Acción de uso directo de mandarinas (fruta medicinal)
        private const string InteractAction = "Interactuar"; // Nombre de la acción de interacción para el cuadro emergente del HUD
        private const string PadInventoryLabel = "Select"; // Botón de inventario/mapa en mando (esquema Hollow Knight)
        private const string KeyboardInventoryLabel = "Tab"; // Tecla de inventario en teclado
        private const string PadPauseLabel = "Start"; // Botón de pausa en mando
        private const string KeyboardPauseLabel = "Esc"; // Tecla de pausa en teclado
        private const string PadEmotesLabel = "Emotes"; // Etiqueta del botón de gestos con mando (sin prefijo de tecla)
        private const string KeyboardEmotesLabel = "T  Emotes"; // Etiqueta del botón de gestos con teclado
        private const float ConsumableHintX = 40f; // Posición horizontal de la pista de consumible bajo el icono de fruta
        private const float ConsumableHintY = 658f; // Posición vertical de la pista de consumible en la barra inferior del HUD
        private const float ConsumableHintWidth = 72f; // Ancho del panel de la pista para alojar R3 del mando
        private const string LaMansionSceneId = "LaMansion"; // Escena de calle de La Mansión para resaltar el tramo industrial en la ruta del HUD
        private const string MansionArenaSceneId = "MansionArena"; // Escena de arena de La Mansión para resaltar el tramo industrial en la ruta del HUD
        private const float ModuleCardStartX = 66f; // Margen izquierdo de las tarjetas de módulos en inventario
        private const float ModuleCardWidth = 364f; // Ancho de cada tarjeta para mostrar 3 módulos (dash, escudo y doble salto)
        private const float ModuleCardGap = 28f; // Separación horizontal uniforme entre tarjetas de módulos
        private const float ModuleCardY = 240f; // Posición vertical de las tarjetas de módulos
        private const float ModuleCardHeight = 365f; // Alto de cada tarjeta de módulo
        private const float ShieldBarWidth = 300f; // Ancho de la barra de energía del escudo dentro de su tarjeta
        private const int MaxHeartSlots = 20; // Capacidad máxima de corazones en el HUD (dos filas de diez)
        private const int HeartsPerRow = 10; // Cantidad de corazones por fila en el panel de estado
        private const float HeartStartX = 39f; // Margen horizontal inicial de los corazones dentro del panel
        private const float HeartStepX = 33f; // Separación horizontal entre corazones consecutivos
        private const float HeartStartY = 31f; // Margen vertical de la primera fila de corazones
        private const float HeartStepY = 28f; // Separación vertical entre la primera y segunda fila de corazones
        private const float HeartWidth = 29f; // Ancho de cada corazón en coordenadas de referencia 1280x720
        private const float HeartHeight = 26f; // Alto de cada corazón en coordenadas de referencia 1280x720
        private const int HeartSiblingBaseIndex = 1; // Índice hermano justo sobre el panel oscuro (índice 0)
        private const float AmmoSlotStartX = 976f; // Borde izquierdo de la fila de balas sobre la casilla del disparador
        private const float AmmoSlotY = 574f; // Altura de las balas sobre la casilla del disparador
        private const float AmmoSlotWidth = 78f; // Ancho útil dentro de la casilla del disparador (82 px)
        private const float AmmoIconWidth = 10f; // Ancho compacto de cada icono de bala para alojar hasta 6 sin salirse
        private const float AmmoIconHeight = 20f; // Alto de cada icono de bala en el HUD
        private const float AmmoIconStepX = 13f; // Separación horizontal entre balas consecutivas (6 balas caben en 75 px)
        private static readonly Color HeartFullColor = new Color(0.97f, 0.24f, 0.29f, 1f); // Color rojo principal de los corazones del HUD
        private Image[] equipmentHud;
        private GameObject[] equipmentLocks;
        private Image[] ammunition;
        private Image provisionIcon;
        private InputHintView[] weaponHints;
        private GameObject[] equippedMarks;
        private SymbolGraphic reticle;
        private RectTransform interactionHint;
        private Image interactionImage;
        private Text interactionKey;
        private SymbolGraphic[] route;
        private Image Icon(Transform parent,Sprite sprite,float x,float y,float w,float h,Color? color=null)
        {
            var image=Rect("Icono",parent,x,y,w,h).gameObject.AddComponent<Image>();image.sprite=sprite;image.preserveAspect=true;image.raycastTarget=false;image.color=color??Color.white;return image;
        }
        private Image Icon(Transform parent,string key,float x,float y,float w,float h,Color? color=null)=>Icon(parent,CampaignArt.Current?.Icon(key),x,y,w,h,color);
        private SymbolGraphic Symbol(Transform parent,SymbolGraphic.Shape shape,float x,float y,float size,Color? tint=null)
        {var symbol=Rect(shape.ToString(),parent,x,y,size,size).gameObject.AddComponent<SymbolGraphic>();symbol.shape=shape;symbol.color=tint??Gold;symbol.raycastTarget=false;return symbol;}
        private InputHintView KeyHint(Transform parent,string action,float x,float y,float width=72)
        {
            var panel=Box(parent,x,y,width,28,new Color(.03f,.09f,.11f,.95f));
            var label=Label(panel.transform,"",3,0,width-6,28,14,TextAnchor.MiddleCenter);label.resizeTextForBestFit=true;label.resizeTextMinSize=10;label.resizeTextMaxSize=16;
            var symbol=Symbol(panel.transform,SymbolGraphic.Shape.Mouse,width*.5f-12,2,24,Cyan);
            var view=panel.gameObject.AddComponent<InputHintView>();view.action=action;view.label=label;view.mouse=symbol;
            return view;
        }
        private void BuildHudHearts()
        {
            hearts=new HeartGraphic[MaxHeartSlots];
            for(int i=0;i<MaxHeartSlots;i++) hearts[i]=CreateHudHeart(i);
        }
        private HeartGraphic CreateHudHeart(int index)
        {
            var rt=Rect("Corazón "+(index+1),hud,HeartStartX+(index%HeartsPerRow)*HeartStepX,HeartStartY+(index/HeartsPerRow)*HeartStepY,HeartWidth,HeartHeight);
            rt.SetSiblingIndex(Mathf.Min(HeartSiblingBaseIndex+index,hud.childCount-1));
            var h=rt.gameObject.AddComponent<HeartGraphic>();
            h.color=HeartFullColor;h.raycastTarget=false;h.gameObject.SetActive(false);return h;
        }
        private void BuildVisualHud()
        {
            Box(hud,24,20,365,116,new Color(.025f,.08f,.09f,.83f));
            BuildHudHearts();
            Icon(hud,"gold",39,94,30,28);goldCount=Label(hud,"0",75,92,90,30,19,TextAnchor.MiddleLeft);
            Icon(hud,"scrap",175,94,30,28);scrapCount=Label(hud,"0",211,92,90,30,19,TextAnchor.MiddleLeft);
            Box(hud,1075,20,180,52,new Color(.025f,.08f,.09f,.83f));Symbol(hud,SymbolGraphic.Shape.Clock,1088,30,30,Cyan);
            clockCount=Label(hud,"00:00:00",1127,26,120,40,19,TextAnchor.MiddleLeft);
            route=new SymbolGraphic[3];
            for(int i=0;i<3;i++){route[i]=Symbol(hud,new[]{SymbolGraphic.Shape.Mountain,SymbolGraphic.Shape.Water,SymbolGraphic.Shape.Factory}[i],1090+i*59,84,30);if(i<2)Symbol(hud,SymbolGraphic.Shape.Arrow,1125+i*59,92,16,new Color(.6f,.7f,.7f,.6f));}
            equipmentHud=new Image[4];equipmentLocks=new GameObject[4];
            weaponHints=new InputHintView[4];equippedMarks=new GameObject[2];
            string[] ids={"sword","gun","dash","shield"},actions={"Atacar","Cambiar arma","Dash","Escudo"};
            for(int i=0;i<4;i++)
            {
                float x=878+i*96;Box(hud,x,598,82,88,new Color(.025f,.08f,.09f,.86f));
                equipmentHud[i]=Icon(hud,ids[i],x+9,603,64,55);weaponHints[i]=KeyHint(hud,actions[i],x+5,659,72);
                if(i<2)equippedMarks[i]=Box(hud,x+6,594,70,4,Gold).gameObject;
                equipmentLocks[i]=Symbol(hud,SymbolGraphic.Shape.Lock,x+29,619,25,new Color(.75f,.83f,.82f)).gameObject;
            }
            ammunition=new Image[CampaignData.MaxAmmoCap];for(int i=0;i<ammunition.Length;i++)ammunition[i]=Icon(hud,"cell",AmmoSlotStartX+i*AmmoIconStepX,AmmoSlotY,AmmoIconWidth,AmmoIconHeight);
            Box(hud,24,604,105,82,new Color(.025f,.08f,.09f,.86f));provisionIcon=Icon(hud,"fruit",30,610,52,44);
            provisionCount=Label(hud,"0",85,614,32,36,20,TextAnchor.MiddleCenter);KeyHint(hud,ConsumableAction,ConsumableHintX,ConsumableHintY,ConsumableHintWidth);
            Symbol(hud,SymbolGraphic.Shape.Pack,154,642,28,Cyan);inventoryKeyLabel=Label(hud,GameInput.UsingGamepad?PadInventoryLabel:KeyboardInventoryLabel,188,640,65,30,17,TextAnchor.MiddleLeft);
            Symbol(hud,SymbolGraphic.Shape.Pause,262,644,24,Cyan);pauseKeyLabel=Label(hud,GameInput.UsingGamepad?PadPauseLabel:KeyboardPauseLabel,292,640,60,30,17,TextAnchor.MiddleLeft);
            var eb=Button(hud,GameInput.UsingGamepad?PadEmotesLabel:KeyboardEmotesLabel,355,638,132,34,Emotes);emotesButtonLabel=eb.GetComponentInChildren<Text>();
            interactionHint=Rect("Interacción",hud,24,282,138,74);Box(interactionHint,0,0,138,74,Ink);
            interactionImage=Icon(interactionHint,"drone",6,7,60,60);interactionKey=Label(interactionHint,GameInput.Label(InteractAction),76,10,50,54,25,TextAnchor.MiddleCenter,Gold);
            interactionHint.gameObject.SetActive(false);
            prompt=Label(hud,"",24,364,340,65,18,TextAnchor.UpperLeft);
            reticle=Symbol(hud,SymbolGraphic.Shape.Reticle,0,0,32,Cyan);reticle.rectTransform.pivot=Vector2.one*.5f;reticle.gameObject.SetActive(false);
        }
        private void RefreshVisualHud(CampaignData d)
        {
            goldCount.text=d.gold.ToString();scrapCount.text=d.scrap.ToString();clockCount.text=FormatTime(d.activeSeconds+(Game.IsTrial?15*d.deaths:0));RefreshTrialHud();
            bool[] unlocked={d.sword,d.gun,d.dash,d.shield};
            for(int i=0;i<4;i++){equipmentHud[i].color=unlocked[i]?Color.white:new Color(.35f,.42f,.43f,.45f);equipmentLocks[i].SetActive(!unlocked[i]);}
            bool firing=d.gun&&d.equippedWeapon=="gun";
            equippedMarks[0].SetActive(d.sword&&!firing);equippedMarks[1].SetActive(firing);
            weaponHints[0].action=firing?"Cambiar arma":"Atacar";weaponHints[1].action=firing?"Atacar":"Cambiar arma";
            reticle.gameObject.SetActive(firing);if(firing)reticle.rectTransform.position=Input.mousePosition;
            int maxAmmo=d.MaximumAmmo;
            float ammoTotalW=(maxAmmo-1)*AmmoIconStepX+AmmoIconWidth;
            float ammoStartX=AmmoSlotStartX+(AmmoSlotWidth-ammoTotalW)*0.5f;
            for(int i=0;i<ammunition.Length;i++)
            {
                bool show=d.gun&&i<maxAmmo;
                ammunition[i].gameObject.SetActive(show);
                if(show){ammunition[i].rectTransform.anchoredPosition=new Vector2(ammoStartX+i*AmmoIconStepX,-AmmoSlotY);ammunition[i].color=i<d.ammunition?Color.white:new Color(.35f,.42f,.43f,.5f);}
            }
            provisionIcon.sprite=CampaignArt.Current?.Icon(d.assignedConsumable);provisionCount.text=(d.assignedConsumable=="fruit"?d.fruit:d.cells).ToString();
            int region=d.scene=="LV1"?0:d.scene.Contains("Miner")||d.scene==LaMansionSceneId||d.scene==MansionArenaSceneId?2:1;
            for(int i=0;i<3;i++)route[i].color=i==region?Gold:new Color(.46f,.61f,.61f,.5f);
            if(inventoryKeyLabel!=null)inventoryKeyLabel.text=GameInput.UsingGamepad?PadInventoryLabel:KeyboardInventoryLabel;
            if(pauseKeyLabel!=null)pauseKeyLabel.text=GameInput.UsingGamepad?PadPauseLabel:KeyboardPauseLabel;
            if(emotesButtonLabel!=null)emotesButtonLabel.text=GameInput.UsingGamepad?PadEmotesLabel:KeyboardEmotesLabel;
            if(interactionHint!=null&&interactionHint.gameObject.activeSelf)interactionKey.text=GameInput.Label(InteractAction);
            RefreshCombatHud(d);
        }
        public void PromptIcon(string key)
        {
            interactionHint.gameObject.SetActive(key!=null);
            if(key==null)return;
            interactionImage.sprite=CampaignArt.Current?.Icon(key);interactionKey.text=GameInput.Label(InteractAction);
        }
        public void ArtPreview()
        {
            screen="art";back=Game.ToMenu;if(page!=null){page.gameObject.SetActive(false);Destroy(page.gameObject);page=null;}
            hud.gameObject.SetActive(false);toastUntil=0;toastRoot.gameObject.SetActive(false);Time.timeScale=1;
        }
        private void ResourceStrip(Transform parent,float y)
        {
            var d=Game.Data;Icon(parent,"gold",68,y,30,28);Label(parent,d.gold.ToString(),106,y,95,32,19);
            Icon(parent,"scrap",215,y,30,28);Label(parent,d.scrap.ToString(),253,y,95,32,19);
            var heart=Rect("Piezas",parent,365,y,28,26).gameObject.AddComponent<HeartGraphic>();heart.color=new Color(1,.35f,.5f);heart.quarters=d.heartPieces;heart.raycastTarget=false;
            Label(parent,d.heartPieces+" / 4",405,y,100,32,19);
        }
        private void VisualInventory()
        {
            var d=Game.Data;if(d==null)return;
            Begin("inventory","INVENTARIO","",Play);ResourceStrip(page,112);
            string[] tabs={"Equipo","Módulos","Provisiones","Misión"};
            for(int i=0;i<tabs.Length;i++){string value=tabs[i];var b=Button(page,value,66+i*290,166,275,48,()=>{tab=value;Inventory();});if(value==tab)Focus(b);}
            if(tab=="Equipo")
            {
                bool water=Game.Player!=null&&Game.Player.aquatic;
                ArtCard(66,"sword","Espada de plasma",water?"Se conserva para los tramos terrestres.":d.sword?"Ataque de corto alcance.":"En el dron de la quebrada.",d.sword,d.sword&&!water,water?"En tierra":d.equippedWeapon=="sword"&&d.sword?"Equipada":"Equipar",()=>{d.equippedWeapon="sword";Game.NotifyChanged();Inventory();});
                ArtCard(664,"gun","Disparador de plasma",d.gun?"Apunta con el mouse.":"Tras el caimán terrestre.",d.gun,d.gun,d.equippedWeapon=="gun"?"Equipado":"Equipar",()=>{d.equippedWeapon="gun";Game.NotifyChanged();Inventory();});
                if(d.gun)for(int i=0;i<d.MaximumAmmo;i++)Icon(page,"cell",940+i*28,448,20,34,i<d.ammunition?Color.white:new Color(.3f,.4f,.4f));
            }
            else if(tab=="Módulos")
            {
                float step=ModuleCardWidth+ModuleCardGap;
                ModuleCard(ModuleCardStartX,"dash","Impulsor",d.dash?"Un impulso para cruzar peligros.":"Lo lleva el Rastreador.",d.dash);
                ModuleCard(ModuleCardStartX+step,"shield","Escudo de plasma",d.shield?"Protege el frente de Juan.":"Tras el caimán acuático.",d.shield);
                if(d.shield){float bx=ModuleCardStartX+step+32f;Box(page,bx,504,ShieldBarWidth,12,new Color(.12f,.25f,.26f));Box(page,bx,504,ShieldBarWidth*d.shieldEnergy/d.MaximumShield,12,Cyan);}
                ModuleCard(ModuleCardStartX+step*2f,null,"Doble salto",d.doubleJump?"Doble salto: pulsa Saltar en el aire.":"Lo protege el Director en MinerTown.",d.doubleJump,true);
            }
            else if(tab=="Provisiones")
            {
                ArtCard(66,"fruit","Fruta medicinal",d.fruit+" / 3",true,d.fruit>0&&d.healthQuarters<d.MaximumHealth,"Usar",()=>{d.Use("fruit");Game.NotifyChanged();Inventory();});
                for(int i=0;i<3;i++){var h=Rect("Curación",page,279+i*35,443,30,27).gameObject.AddComponent<HeartGraphic>();h.color=new Color(1,.3f,.35f);h.quarters=4;h.raycastTarget=false;}
                ArtCard(664,"cell","Celda de reserva",d.cells+" / 3    ·    +50",true,d.cells>0&&d.shield&&d.shieldEnergy<d.MaximumShield,"Usar",()=>{d.Use("cell");Game.NotifyChanged();Inventory();});
                Button(page,d.assignedConsumable=="fruit"?"Asignada  ["+GameInput.Label(ConcentrarAction)+"]":"Asignar",100,549,482,44,()=>{d.assignedConsumable="fruit";Inventory();});
                Button(page,d.assignedConsumable=="cell"?"Asignada  ["+GameInput.Label(ConcentrarAction)+"]":"Asignar",698,549,482,44,()=>{d.assignedConsumable="cell";Inventory();});
            }
            else
            {
                Box(page,66,240,1148,360,Panel);
                string[] names={"Mara","Tico","Luma"},ids={"MARA","TICO","LUMA"};
                for(int i=0;i<3;i++)
                {
                    bool rescued=d.rescues.Contains(ids[i]);float x=115+i*205;
                    Icon(page,CampaignArt.Current.allies[i],x,265,140,175,rescued?Color.white:new Color(.27f,.35f,.35f));
                    Label(page,names[i],x,447,140,38,22,TextAnchor.MiddleCenter,Gold);
                    Symbol(page,rescued?SymbolGraphic.Shape.Check:SymbolGraphic.Shape.Lock,x+54,493,30,rescued?Cyan:Color.gray);
                }
                for(int i=0;i<6;i++)
                {
                    int index=i;float x=788+(i%3)*112,y=275+(i/3)*105;bool owned=i<d.records.Count;
                    var button=Button(page,"",x-6,y-6,88,88,()=>RecordDetail(d.records[index]),owned);button.name="Prueba "+(i+1);
                    Icon(button.transform,"record",6,6,76,76,owned?Color.white:new Color(.25f,.35f,.35f));
                }
                Icon(page,"key",881,498,76,56,d.maintenanceKey?Color.white:new Color(.25f,.35f,.35f));
            }
        }
        private void ModuleCard(float x,string key,string title,string description,bool owned,bool upArrowIcon=false)
        {
            Box(page,x,ModuleCardY,ModuleCardWidth,ModuleCardHeight,Panel);Label(page,title,x+20,258,300,40,22,TextAnchor.MiddleLeft,Gold);
            if(owned)Symbol(page,SymbolGraphic.Shape.Check,x+318,266,24,Cyan);
            if(upArrowIcon){var arrow=Symbol(page,SymbolGraphic.Shape.Arrow,x+137,325,90,owned?Cyan:new Color(.3f,.4f,.4f));arrow.rectTransform.pivot=Vector2.one*.5f;arrow.rectTransform.anchoredPosition=new Vector2(x+ModuleCardWidth*.5f,-370);arrow.rectTransform.localRotation=Quaternion.Euler(0,0,90);}
            else Icon(page,key,x+122,310,120,120,owned?Color.white:new Color(.3f,.4f,.4f));
            if(!owned)Symbol(page,SymbolGraphic.Shape.Lock,x+163,351,38,new Color(.8f,.85f,.85f));
            Label(page,description,x+22,434,320,68,18,TextAnchor.MiddleCenter);
            Button(page,owned?"Disponible":"Bloqueado",x+24,528,316,48,()=>{},false);
        }
        private void ArtCard(float x,string key,string title,string description,bool owned,bool enabled,string action,Action click)
        {
            Box(page,x,240,550,365,Panel);Label(page,title,x+24,261,502,44,24,TextAnchor.MiddleLeft,Gold);
            Icon(page,key,x+28,327,160,160,owned?Color.white:new Color(.3f,.4f,.4f));
            if(!owned)Symbol(page,SymbolGraphic.Shape.Lock,x+89,382,39,new Color(.8f,.85f,.85f));
            Label(page,description,x+213,338,306,102,20,TextAnchor.MiddleLeft);
            if(owned)Symbol(page,SymbolGraphic.Shape.Check,x+482,270,24,Cyan);
            Button(page,action,x+34,492,482,48,click??(()=>{}),enabled);
        }
        private void RecordDetail(string id)
        {
            string title=id=="REC_B01"?"Muestreo de cabecera":id=="REC_B02"?"Orden de vigilancia":"Registro recuperado";
            string content=id=="REC_B01"?
                "Mara midió el agua antes y después del paso de los convoyes. Los residuos aparecen río abajo, junto al pantano. El taller enviaba las muestras cuando llegó el Rastreador.":
                id=="REC_B02"?"La orden lleva el sello de MinerTown: retener los registros del río y mantener abierta la ruta de carga. El siguiente puesto está en el humedal. El Rastreador protegía el transporte de residuos.":
                "Una prueba de la actividad industrial en la cuenca. Consérvala para reconstruir el origen de los vertidos.";
            if(id=="REC_P01"){title="Condensador de vertidos";content="El puesto extrae energía de los residuos que llegan de MinerTown. La abrazadera obliga al caimán a vigilar la orilla. Mara reconoce el condensador: puede convertirlo en un disparador sellado para seguir el rastro bajo el agua.";}
            if(id=="REC_A01"){title="Plano de mantenimiento";content="Tico encontró una ruta de evacuación dentro de las tuberías. La compuerta se abre al liberar la campana de aire. Más allá del guardián, el conducto asciende hacia las canteras de MinerTown, donde nacen los vertidos.";}
            if(id=="REC_M01"){title="Libro de descargas";content="El conducto lleva residuos desde las bombas hasta el pantano. Las fechas coinciden con las muestras de Mara. El Director autorizó mantener el bombeo incluso cuando las mediciones superaron los límites internos de la instalación.";}
            if(id=="REC_M02"){title="Registro de cierre manual";content="Luma conservó una copia del procedimiento. La llave de mantenimiento permite alcanzar la sala de control, pero primero hay que neutralizar el exotraje del Director. Después, la válvula principal puede cerrarse sin cuenta regresiva ni reiniciar las bombas.";}
            Begin("record",title,"",Inventory);Icon(page,"record",100,224,240,240);
            Label(page,content,400,230,745,270,26,TextAnchor.MiddleLeft);
        }
    }
}
