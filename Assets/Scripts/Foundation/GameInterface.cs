using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JuanCapi
{
    public sealed partial class GameInterface : MonoBehaviour
    {
        private static readonly Color Ink = new Color(.035f,.09f,.11f,.97f);
        private static readonly Color Panel = new Color(.065f,.135f,.13f,.98f);
        private static readonly Color Gold = new Color(.91f,.76f,.43f);
        private static readonly Color Cyan = new Color(.39f,.9f,.84f);
        private GameRuntime Game => GameRuntime.Instance;
        private RectTransform stage, page, hud, toastRoot;
        private Text toast, prompt;
        private HeartGraphic[] hearts;
        private readonly List<Texture2D> thumbnails = new List<Texture2D>();
        private Font font;
        private float toastUntil, displayUntil;
        private Action back, afterMessage, returnSettings;
        private string screen = "menu", tab = "Equipo", rebind;
        private int rebindFrame;
        private GameSettings oldDisplay;
        private Text displayTimer;
        private EventSystem events;
        private CanvasScaler scaler;
        private float nextNavTime;
        private Vector2 lastNavDir;
        private int menuInputUnlockFrame;
        private bool waitConfirmRelease, waitCancelRelease;
        private Text backButtonLabel;
        private SymbolGraphic menuNavMouse;
        private Text menuNavLabel;
        private readonly List<KeyValuePair<string, Text>> controlActionLabels = new List<KeyValuePair<string, Text>>();
        private const int MenuTransitionLockFrames = 1; // Frames de bloqueo tras cambiar de pantalla para evitar doble confirmación o cancelación
        private const float MenuNavDeadzone = 0.35f; // Zona muerta del stick izquierdo al navegar menús con mando
        private const float MenuNavInitialDelay = 0.3f; // Espera inicial en segundos antes de repetir navegación direccional
        private const float MenuNavRepeatDelay = 0.14f; // Intervalo en segundos entre pasos al mantener dirección en menús
        private const float MenuSliderStep = 0.05f; // Incremento por paso al ajustar deslizadores con mando
        private const string SubmitAxisName = "Submit"; // Eje de confirmación de uGUI reservado a teclado (el mando usa GameInterface)
        private const string CancelAxisName = "Cancel"; // Eje de cancelación de uGUI desactivado para evitar doble retroceso
        private const string HorizontalAxisName = "Horizontal"; // Eje horizontal de uGUI restringido a teclado
        private const string VerticalAxisName = "Vertical"; // Eje vertical de uGUI restringido a teclado
        // Restringe StandaloneInputModule a teclado y ratón para que GameInterface sea el único responsable del mando.
        private sealed class MenuInputOverride : BaseInput
        {
            public GameInterface owner;
            public override bool GetButtonDown(string buttonName)
            {
                if (owner != null && owner.IsMenuInputLocked) return false;
                if (buttonName == SubmitAxisName) return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
                if (buttonName == CancelAxisName) return false;
                return false;
            }
            public override float GetAxisRaw(string axisName)
            {
                if (owner != null && owner.IsMenuInputLocked) return 0f;
                if (axisName == HorizontalAxisName) return (Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
                if (axisName == VerticalAxisName) return (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
                return 0f;
            }
        }
        private bool IsMenuInputLocked => Time.frameCount <= menuInputUnlockFrame;
        private void LockMenuInput()
        {
            menuInputUnlockFrame = Time.frameCount + MenuTransitionLockFrames;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            waitConfirmRelease = pad != null && pad.buttonSouth.isPressed;
            waitCancelRelease = pad != null && (pad.buttonEast.isPressed || pad.startButton.isPressed);
        }
        private const string PadBackLabel = "Volver  [B]"; // Texto del botón de volver con mando (botón B estilo Hollow Knight)
        private const string KeyboardBackLabel = "Volver  [Esc]"; // Texto del botón de volver con teclado
        private const string PadMenuNavLabel = "Stick/Cruceta + A"; // Pista de navegación y selección con mando (esquema Hollow Knight)
        private const string KeyboardMenuNavLabel = "/   Flechas + Enter"; // Pista de navegación con ratón y teclado
        private const float MenuNavPadX = 70f; // Posición horizontal de la pista de menú con mando
        private const float MenuNavKeyboardX = 112f; // Posición horizontal de la pista de menú con ratón
        private const float MenuNavY = 638f; // Posición vertical de la pista de navegación en el menú principal
        private const float MenuNavWidth = 420f; // Ancho del contenedor para las pistas de navegación
        private const float MenuNavHeight = 34f; // Alto del contenedor para las pistas de navegación
        private const int MenuNavFontSize = 17; // Tamaño tipográfico de la pista de navegación del menú
        private const int QuartersPerHeart = HeartGraphic.MaxQuarters; // Cuartos de vida equivalentes a un corazón entero
        private const int LowHealthThresholdQuarters = HeartGraphic.MaxQuarters; // Umbral de vida baja (un corazón o menos) para el pulso de alerta
        private const float LowHealthPulseMinAlpha = 0.72f; // Opacidad mínima del pulso de alerta con poca vida
        private const float LowHealthPulseAmplitude = 0.28f; // Amplitud de oscilación del pulso de alerta con poca vida
        private const float LowHealthPulseFrequency = 4f; // Frecuencia del pulso de alerta con poca vida
        private static readonly Color LowHealthHeartColor = new Color(1f, 0.2f, 0.25f, 1f); // Tinte rojo intenso del pulso de alerta en vida baja
        private bool heartsNeedRefresh = true;
        public bool IsOpen => screen != "game";
        public string ScreenName => screen;
        private void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasObject = new GameObject("Interfaz", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform,false);
            var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
            scaler=canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1280,720);
            var center=new GameObject("Zona segura",typeof(RectTransform)); center.transform.SetParent(canvasObject.transform,false); stage=center.GetComponent<RectTransform>();
            stage.anchorMin=stage.anchorMax=new Vector2(.5f,.5f); stage.sizeDelta=new Vector2(1280,720);
            hud = Rect("HUD",stage,0,0,1280,720);
            BuildVisualHud();
            hud.gameObject.SetActive(false);
            toastRoot=Rect("Notificación",stage,290,650,700,46); Box(toastRoot,0,0,700,46,Ink);
            toast=Label(toastRoot,"",12,0,676,46,19,TextAnchor.MiddleCenter); toastRoot.gameObject.SetActive(false);
            var e=new GameObject("Entrada UI",typeof(EventSystem),typeof(StandaloneInputModule),typeof(MenuInputOverride)); e.transform.SetParent(transform,false); events=e.GetComponent<EventSystem>();
            var inputOverride=e.GetComponent<MenuInputOverride>(); inputOverride.owner=this;
            e.GetComponent<StandaloneInputModule>().inputOverride=inputOverride;
        }
        private void Update()
        {
            scaler.matchWidthOrHeight=Screen.width/(float)Math.Max(1,Screen.height)<16f/9f?0:1;
            toastRoot.gameObject.SetActive(SwampLevel.Current?.Diving!=true&&screen!="art"&&screen!="cinematic"&&screen!="trial-result"&&screen!="complete"&&Time.unscaledTime<toastUntil);
            var d=Game.Data;
            if(d!=null)
            {
                bool hudVisible=!IsOpen&&SwampLevel.Current?.Diving!=true;
                bool hudActivated=hudVisible&&!hud.gameObject.activeSelf;
                hud.gameObject.SetActive(hudVisible);
                RefreshHudHearts(d,hudVisible,hudActivated||heartsNeedRefresh);
                RefreshVisualHud(d);
            }
            else hud.gameObject.SetActive(false);
            if (Game.Busy) return;
            if(d!=null&&screen=="game"&&Game.CanPlay&&GameInput.Down("Consumible"))ExecuteFruitUse();
            if(d!=null&&screen=="game"&&Input.GetKeyDown(KeyCode.T)){Emotes();return;}
            if(screen=="emotes")
            {
                if(Input.GetKeyDown(KeyCode.T)){Play();return;}
                for(int i=0;i<3;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))){StartEmote(i);return;}
            }
            if(oldDisplay!=null)
            {
                if(displayTimer!=null) displayTimer.text=$"Confirma el cambio en {Mathf.CeilToInt(displayUntil-Time.unscaledTime)} s.";
                if(Time.unscaledTime>=displayUntil) RevertDisplay();
            }
            if(rebind!=null)
            {
                var pad=UnityEngine.InputSystem.Gamepad.current;
                if(Time.frameCount<=rebindFrame+1) return;
                if(Input.GetKeyDown(KeyCode.Escape)||(pad!=null&&pad.buttonEast.wasPressedThisFrame)) { rebind=null; Controls(); return; }
                foreach(KeyCode k in Enum.GetValues(typeof(KeyCode))) if(Input.GetKeyDown(k) && Game.Settings.Rebind(rebind,k))
                { rebind=null; PersistSettings(); Controls(); return; }
                return;
            }
            var padCurrent=UnityEngine.InputSystem.Gamepad.current;
            GameInput.PollDevice();
            if(waitConfirmRelease&&(padCurrent==null||!padCurrent.buttonSouth.isPressed)) waitConfirmRelease=false;
            if(waitCancelRelease&&(padCurrent==null||(!padCurrent.buttonEast.isPressed&&!padCurrent.startButton.isPressed))) waitCancelRelease=false;
            if(IsOpen&&IsMenuInputLocked)
            {
                if(backButtonLabel!=null&&backButtonLabel.gameObject.activeInHierarchy) backButtonLabel.text=GameInput.UsingGamepad?PadBackLabel:KeyboardBackLabel;
                if(screen=="menu") RefreshMenuNavHint();
                return;
            }
            bool padCancel=!waitCancelRelease&&(GameInput.StartDown()||(IsOpen&&padCurrent!=null&&padCurrent.buttonEast.wasPressedThisFrame));
            bool cancel=Input.GetKeyDown(KeyCode.Escape)||padCancel;
            if(cancel)
            {
                var emote=Game.Player!=null?Game.Player.GetComponent<PlayerEmotes>():null;
                if(screen=="game"&&emote!=null&&emote.Active){emote.Cancel();return;}
                if(screen=="game") Pause();
                else if(back!=null) { CampaignAudio.Play("cancel",true); back.Invoke(); }
                return;
            }
            if((Input.GetKeyDown(KeyCode.Tab)||(padCurrent!=null&&padCurrent.selectButton.wasPressedThisFrame)) && d!=null)
            { if(screen=="game") Inventory(); else if(screen=="inventory") Play(); }
            if(backButtonLabel!=null&&backButtonLabel.gameObject.activeInHierarchy)
                backButtonLabel.text=GameInput.UsingGamepad?PadBackLabel:KeyboardBackLabel;
            if(screen=="menu") RefreshMenuNavHint();
            if(screen=="controls"&&controlActionLabels.Count>0)
                for(int i=0;i<controlActionLabels.Count;i++)
                    if(controlActionLabels[i].Value!=null&&controlActionLabels[i].Value.gameObject.activeInHierarchy)
                        controlActionLabels[i].Value.text=controlActionLabels[i].Key+"   ["+GameInput.Label(controlActionLabels[i].Key)+"]";
            if(IsOpen) UpdateMenuNavigation();
        }
        private void Begin(string name, string title, string subtitle, Action onBack=null)
        {
            LockMenuInput();
            screen=name; back=onBack; rebind=null;
            backButtonLabel=null; controlActionLabels.Clear(); menuNavLabel=null; menuNavMouse=null;
            if(page!=null) { page.gameObject.SetActive(false); Destroy(page.gameObject); }
            foreach(var t in thumbnails) Destroy(t); thumbnails.Clear();
            page=Rect(name,stage,0,0,1280,720); Box(page,0,0,1280,720,Ink);
            var bg=CampaignArt.Current!=null?CampaignArt.Current.sierra.texture:Resources.Load<Texture2D>("Foundation/MenuForest");
            if(bg!=null && name=="menu")
            {
                var image=Rect("Sierra",page,-405,0,2160,720).gameObject.AddComponent<RawImage>(); image.texture=bg; image.color=new Color(.8f,.88f,.92f,1); image.raycastTarget=false;
                Box(page,0,0,590,720,new Color(.025f,.08f,.1f,.92f));
                if(CampaignArt.Current!=null)Icon(page,CampaignArt.Current.menuHero,762,272,370,370);
            }
            Label(page,title,64,40,1152,64,34,TextAnchor.MiddleLeft,Gold);
            Label(page,subtitle,66,106,1140,42,18,TextAnchor.UpperLeft,new Color(.7f,.82f,.8f));
            if(onBack!=null) { var b=Button(page,GameInput.UsingGamepad?PadBackLabel:KeyboardBackLabel,1020,644,196,44,onBack); backButtonLabel=b.GetComponentInChildren<Text>(); Focus(b); }
            toastRoot.SetAsLastSibling();
            hud.gameObject.SetActive(false); Time.timeScale=0;
        }
        private const float MenuButtonStartY=316f,MenuButtonStepY=62f,MenuButtonHeight=52f; // Columna del menú principal (5 botones sin pisar la pista de navegación)
        public void MainMenu()
        {
            Game.Store.Refresh();
            Begin("menu","JUAN CAPI","GUARDIANES DEL RÍO");
            Symbol(page,SymbolGraphic.Shape.Mountain,80,206,46,Gold);Symbol(page,SymbolGraphic.Shape.Arrow,158,220,23,Cyan);
            Symbol(page,SymbolGraphic.Shape.Water,218,206,46,Gold);Symbol(page,SymbolGraphic.Shape.Arrow,296,220,23,Cyan);Symbol(page,SymbolGraphic.Shape.Factory,356,206,46,Gold);
            var first=Button(page,"Continuar partida",68,MenuButtonStartY,380,MenuButtonHeight,()=>History(MainMenu),Game.Store.HasRecords||Game.Store.IsBlocked);
            Button(page,"Nueva partida",68,MenuButtonStartY+MenuButtonStepY,380,MenuButtonHeight,()=>Confirm("¿Comenzar una nueva aventura?",Game.Store.HasRecords?
                "Se reemplazará la campaña actual: guardado manual y todos los autoguardados. Esta acción no se puede deshacer desde el juego.":
                "Juan comienza en la sierra con tres corazones. La espada espera en el dron caído.",()=>Game.NewCampaign(true),MainMenu),!Game.Store.IsBlocked);
            Button(page,"Ajustes",68,MenuButtonStartY+MenuButtonStepY*2,380,MenuButtonHeight,()=>Settings(MainMenu));
            Button(page,"Borrar partidas",68,MenuButtonStartY+MenuButtonStepY*3,380,MenuButtonHeight,()=>Confirm("¿Borrar las partidas guardadas?",
                "Se borrarán el guardado manual y todos los autoguardados. Tus ajustes y récords de Contrarreloj se conservan. Esta acción no se puede deshacer.",
                ()=>{ if(!Game.Store.DeleteAll(out string error)) Toast(error); MainMenu(); },MainMenu,"Borrar"),Game.Store.HasRecords||Game.Store.IsBlocked);
            Button(page,"Salir",68,MenuButtonStartY+MenuButtonStepY*4,380,MenuButtonHeight,Quit);
            Button(page,"Contrarreloj",790,570,340,56,TrialMenu,Game.TrialUnlocked(1));
            Button(page,"Trucos",790,636,340,48,()=>{developerBack=MainMenu;DeveloperPage();});
            menuNavMouse=Symbol(page,SymbolGraphic.Shape.Mouse,70,642,26,Cyan);
            menuNavLabel=Label(page,GameInput.UsingGamepad?PadMenuNavLabel:KeyboardMenuNavLabel,GameInput.UsingGamepad?MenuNavPadX:MenuNavKeyboardX,MenuNavY,MenuNavWidth,MenuNavHeight,MenuNavFontSize,TextAnchor.MiddleLeft);
            RefreshMenuNavHint();
            Focus(first.interactable?first:page.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.interactable));
        }
        private void RefreshMenuNavHint()
        {
            if(menuNavLabel==null||!menuNavLabel.gameObject.activeInHierarchy) return;
            bool pad=GameInput.UsingGamepad;
            if(menuNavMouse!=null) menuNavMouse.gameObject.SetActive(!pad);
            menuNavLabel.text=pad?PadMenuNavLabel:KeyboardMenuNavLabel;
            menuNavLabel.rectTransform.anchoredPosition=new Vector2(pad?MenuNavPadX:MenuNavKeyboardX,-MenuNavY);
        }
        public void EnsureInput()
        {
            if(events!=null) events.enabled=true;
            foreach(var e in FindObjectsByType<EventSystem>(FindObjectsSortMode.None)) if(e!=events) e.enabled=false;
        }
        public void Play()
        {
            if(Game.Cinematic){ResumeCinematic();return;}
            LockMenuInput();
            screen="game"; back=null; if(page!=null) { page.gameObject.SetActive(false); Destroy(page.gameObject); page=null; }
            heartsNeedRefresh=true;
            Time.timeScale=1; Game.ResumeInput(); prompt.text="";PromptIcon(null);
        }
        private void RefreshHudHearts(CampaignData d,bool hudVisible,bool forceRefresh)
        {
            if(hearts==null||hearts.Length!=MaxHeartSlots) BuildHudHearts();
            int visibleCount=Mathf.Clamp(d.maxHearts,0,MaxHeartSlots);
            Color heartTint=d.healthQuarters<=LowHealthThresholdQuarters&&!Game.Settings.reducedFlashes
                ?new Color(LowHealthHeartColor.r,LowHealthHeartColor.g,LowHealthHeartColor.b,LowHealthPulseMinAlpha+LowHealthPulseAmplitude*Mathf.Sin(Time.unscaledTime*LowHealthPulseFrequency))
                :HeartFullColor;
            for(int i=0;i<MaxHeartSlots;i++)
            {
                if(hearts[i]==null) hearts[i]=CreateHudHeart(i);
                var h=hearts[i];
                if(h==null) continue;
                bool active=i<visibleCount;
                bool becameActive=active&&!h.gameObject.activeSelf;
                if(h.gameObject.activeSelf!=active) h.gameObject.SetActive(active);
                h.SetQuarters(Mathf.Clamp(d.healthQuarters-i*QuartersPerHeart,0,QuartersPerHeart));
                h.color=heartTint;
                if(active&&hudVisible&&(forceRefresh||becameActive)) h.ForceRefresh();
            }
            if(hudVisible) heartsNeedRefresh=false;
        }
        public void Pause()
        {
            Begin("pause","PAUSA","Tu aventura se detiene mientras consultas este menú.",Play);
            Focus(Button(page,"Continuar",395,185,490,58,Play));
            Button(page,"Inventario",395,260,490,58,Inventory);
            Button(page,"Sistema",395,335,490,58,SystemMenu);
            Button(page,"Ajustes",395,410,490,58,()=>Settings(Pause));
            Button(page,"Trucos",395,485,490,58,()=>{developerBack=Pause;DeveloperPage();});
        }
        public void SystemMenu()
        {
            if(Game.IsTrial){TrialSystem();return;}
            Begin("system","SISTEMA","Un guardado manual y cinco autoguardados de tu campaña.",Pause);
            Focus(Button(page,"Guardar",365,178,550,60,SaveConfirmation,!Game.IsPractice));
            Button(page,"Cargar partida",365,254,550,60,()=>History(SystemMenu),Game.Store.HasRecords);
            Button(page,"Volver al menú principal",365,330,550,60,()=>Confirm("¿Volver al menú?","Se perderán los avances posteriores al último guardado. Puedes cancelar y guardar antes de salir.",Game.ToMenu,SystemMenu));
            Button(page,"Salir del juego",365,406,550,60,()=>Confirm("¿Salir del juego?","Los avances sin guardar se perderán. Guarda desde Sistema antes de cerrar.",Quit,SystemMenu));
            if(Game.IsPractice) Label(page,"Sesión de prueba: la campaña está protegida.",200,510,880,44,20,TextAnchor.MiddleCenter);
        }
        private void SaveConfirmation()
        {
            var old=Game.Store.Records().FirstOrDefault(r=>r.kind=="Manual");
            Begin("confirm","¿Guardar la partida?","El autoguardado no sustituye este registro manual.",SystemMenu);
            Box(page,130,180,1020,350,Panel);
            var preview=new SaveRecord{thumbnail=Game.CaptureThumbnail()};Thumbnail(page,preview,170,220,250,140);
            Label(page,Game.Data.region,460,215,640,45,26,TextAnchor.MiddleLeft,Gold);
            Label(page,DateTime.Now.ToString("dd/MM/yyyy HH:mm")+"  ·  "+FormatTime(Game.Data.activeSeconds),460,267,640,38,20);
            Label(page,old==null?"Crearás tu guardado manual.":"Reemplaza el manual de "+LocalDate(old.savedUtc)+".",460,315,640,75,20);
            Button(page,"Guardar",230,430,380,60,()=>StartCoroutine(SaveFromMenu()));
            Focus(Button(page,"Cancelar",670,430,380,60,SystemMenu));
        }
        private System.Collections.IEnumerator SaveFromMenu()
        {
            Begin("saving","GUARDANDO…","Espera a que se confirme el guardado antes de cerrar el juego.");
            yield return null;
            if(Game.Save(true,Game.Data.region))SystemMenu();
        }
        public void History(Action onBack)
        {
            Begin("history","CARGAR PARTIDA","Selecciona un registro. Cargar restaura también los objetos y el progreso de ese momento.",onBack);
            if(Game.Store.IsBlocked)
            {
                Label(page,Game.Store.Error,90,190,1100,110,22);
                if(Game.Store.RecoveryAvailable) Focus(Button(page,"Recuperar respaldo",350,340,580,64,()=>Confirm("¿Recuperar el respaldo?","Se restaurará la copia anterior válida. El archivo dañado se conservará para diagnóstico.",()=>{
                    if(Game.Store.Recover(out string error)) History(onBack); else Message(error);
                },()=>History(onBack),"Recuperar")));
                return;
            }
            var records=Game.Store.Records(); Button first=null; int row=0;
            foreach(var record in records)
            {
                var r=record; float y=163+row++*76;
                var b=Button(page,"",66,y,1148,67,()=>Confirm("¿Cargar este registro?",$"{r.kind} · {r.data.region}\n{LocalDate(r.savedUtc)} · {FormatTime(r.data.activeSeconds)}\nSe perderán los avances actuales sin guardar.",()=>Game.LoadRecord(r),()=>History(onBack),"Cargar"));
                if(first==null) first=b;
                Thumbnail(b.transform,r,8,5,100,56);
                Label(b.transform,r.kind.ToUpperInvariant(),126,5,220,26,16,TextAnchor.MiddleLeft,Gold);
                Label(b.transform,r.data.region+"  ·  "+r.label,126,30,630,30,17);
                Label(b.transform,LocalDate(r.savedUtc)+"   "+FormatTime(r.data.activeSeconds),700,4,430,25,16,TextAnchor.MiddleRight);
                for(int h=0;h<Math.Min(r.data.maxHearts,20);h++)
                {
                    var heart=Rect("Vida",b.transform,750+h*17,36,15,15).gameObject.AddComponent<HeartGraphic>();
                    heart.color=new Color(.97f,.24f,.29f); heart.raycastTarget=false; heart.quarters=Mathf.Clamp(r.data.healthQuarters-h*4,0,4); heart.raycastTarget=false;
                }
            }
            if(records.Count==0) Label(page,"Aún no hay una partida guardada.",120,220,1000,70,24,TextAnchor.MiddleCenter);
            Focus(first);
        }
        public void Inventory() { VisualInventory(); }
        private void Item(string name,string description,float y,bool enabled,Action action,string actionName)
        { Label(page,name,100,y,620,38,25,TextAnchor.MiddleLeft,Gold); Label(page,description,100,y+45,610,65,19); Button(page,actionName,740,y+15,370,52,action??(()=>{}),enabled); }
        private const float BankColLeftX = 66f; // Posición X de la columna izquierda del banco
        private const float BankColRightX = 654f; // Posición X de la columna derecha del banco
        private const float BankStartY = 152f; // Posición Y inicial de las tarjetas del banco
        private const float BankRowStepY = 116f; // Separación vertical entre filas de tarjetas del banco
        private const float BankCardWidth = 560f; // Ancho de cada tarjeta del banco en dos columnas
        private const float BankCardHeight = 104f; // Alto de cada tarjeta del banco para caber sin invadir Volver
        private const float BankTextOffsetX = 16f; // Margen interior izquierdo de textos en tarjeta del banco
        private const float BankTextWidth = 370f; // Ancho disponible para textos antes del botón Comprar
        private const float BankBuyButtonOffsetX = 394f; // Posición X relativa del botón Comprar en la tarjeta
        private const float BankBuyButtonOffsetY = 26f; // Posición Y relativa del botón Comprar en la tarjeta
        private const float BankBuyButtonWidth = 150f; // Ancho del botón Comprar en cada tarjeta del banco
        private const float BankBuyButtonHeight = 50f; // Alto del botón Comprar en cada tarjeta del banco
        private const int BankLeftColumnCount = 4; // Cantidad de filas en la columna izquierda (5 mejoras + 2 provisiones = 4 + 3)

        public void Bank(string shelter)
        {
            if(Game.IsTrial){Toast("Equipo fijo: el banco no se utiliza en contrarreloj.");return;}
            var d=Game.Data; Begin("bank","BANCO DEL REFUGIO",$"Oro {d.gold} · Chatarra {d.scrap} · Cada compra se autoguarda.",Play);
            string[] ids={"reload","shield","magazine","swift","reach","fruit","cell"};
            Button firstBuyable=null;
            for(int i=0;i<ids.Length;i++)
            {
                string id=ids[i];
                bool leftCol=i<BankLeftColumnCount;
                float x=leftCol?BankColLeftX:BankColRightX;
                float y=BankStartY+(leftCol?i:i-BankLeftColumnCount)*BankRowStepY;
                string problem=d.PurchaseProblem(id,shelter);
                Box(page,x,y,BankCardWidth,BankCardHeight,Panel);
                Label(page,BankTitle(d,id),x+BankTextOffsetX,y+8f,BankTextWidth,28f,19,TextAnchor.MiddleLeft,Gold);
                Label(page,BankPriceText(d,id),x+BankTextOffsetX,y+36f,BankTextWidth,22f,15,TextAnchor.MiddleLeft,Cyan);
                Label(page,problem??BankNextEffect(d,id),x+BankTextOffsetX,y+58f,BankTextWidth,40f,15,TextAnchor.UpperLeft);
                var button=Button(page,"Comprar",x+BankBuyButtonOffsetX,y+BankBuyButtonOffsetY,BankBuyButtonWidth,BankBuyButtonHeight,()=>{if(Game.Transaction(s=>s.Purchase(id,shelter),"Compra confirmada"))Bank(shelter);},problem==null);
                if(firstBuyable==null&&button.interactable) firstBuyable=button;
            }
            Focus(firstBuyable);
        }
        private static string BankTitle(CampaignData d,string id)
        {
            if(id=="fruit") return $"Fruta medicinal ({d.fruit}/3)";
            if(id=="cell") return $"Celda de reserva ({d.cells}/3)";
            string name=id=="reload"?"Recarga rápida":id=="shield"?"Escudo reforzado":id=="magazine"?"Cargador":id=="swift"?"Filo veloz":"Hoja larga";
            return $"{name} · Nivel {d.UpgradeLevel(id)}/{CampaignData.MaxUpgradeLevel}";
        }
        private static string BankPriceText(CampaignData d,string id)
        {
            if(CampaignData.IsUpgradeId(id)&&d.UpgradeLevel(id)>=CampaignData.MaxUpgradeLevel) return "Nivel máximo";
            d.NextPurchaseCost(id,out int goldCost,out int scrapCost);
            return scrapCost>0?$"Siguiente: {goldCost} oro + {scrapCost} chatarra":$"{goldCost} oro";
        }
        private static string BankNextEffect(CampaignData d,string id)
        {
            if(id=="fruit") return "Recupera 3 corazones al usarla.";
            if(id=="cell") return "Restaura 50 de energía al escudo.";
            int next=Mathf.Min(CampaignData.MaxUpgradeLevel,d.UpgradeLevel(id)+1);
            if(id=="reload") return $"Recarga completa en {CampaignData.ReloadSecondsByLevel[next]:0.0} s.";
            if(id=="shield") return $"Energía máxima de {CampaignData.BaseShield+next*CampaignData.ShieldPerLevel}.";
            if(id=="magazine") return $"Cargador de {CampaignData.BaseAmmo+next} balas.";
            if(id=="swift") return $"Espada +{Mathf.RoundToInt(next*CampaignData.SwiftBonusPerLevel*100f)} % velocidad de ataque.";
            return $"Espada +{Mathf.RoundToInt(next*CampaignData.ReachBonusPerLevel*100f)} % alcance y tajo.";
        }
        public void Settings(Action onBack)
        {
            returnSettings=onBack;
            Begin("settings","AJUSTES","Los ajustes son del dispositivo y no borran tu campaña.",()=>{PersistSettings();onBack();});
            var s=Game.Settings;
            Slider("Volumen general",s.master,165,v=>{s.master=v;s.Apply();});
            Slider("Música",s.music,215,v=>s.music=v); Slider("Efectos",s.effects,265,v=>s.effects=v);
            Slider("Ambiente",s.ambience,315,v=>s.ambience=v);
            Button(page,"Escala de texto: "+(s.uiScale>1?"125 %":"100 %"),66,362,550,50,()=>{s.uiScale=s.uiScale>1?1:1.25f;Settings(onBack);});
            Button(page,"Subtítulos: "+(s.subtitleScale>1?"Grandes":"Normales"),658,362,556,50,()=>{s.subtitleScale=s.subtitleScale>1?1:1.25f;Settings(onBack);});
            Button(page,"Destellos reducidos: "+(s.reducedFlashes?"Sí":"No"),66,426,550,50,()=>{s.reducedFlashes=!s.reducedFlashes;Settings(onBack);});
            Button(page,"Vibración de cámara: "+(s.cameraShake?"Sí":"No"),658,426,556,50,()=>{s.cameraShake=!s.cameraShake;Settings(onBack);});
            Focus(Button(page,"Controles",66,500,550,55,Controls));
            Button(page,"Pantalla",658,500,556,55,DisplaySettings);
        }
        private void Controls()
        {
            Begin("controls","CONTROLES","Selecciona una acción y pulsa una tecla o botón del mouse. Las teclas duplicadas se intercambian.",()=>Settings(returnSettings));
            controlActionLabels.Clear();
            for(int i=0;i<Game.Settings.bindings.Count;i++)
            {
                var binding=Game.Settings.bindings[i]; int col=i/6,row=i%6;
                var b=Button(page,binding.action+"   ["+GameInput.Label(binding.action)+"]",66+col*590,165+row*65,560,52,()=>{
                    Begin("rebind","REASIGNAR: "+binding.action,GameInput.UsingGamepad?"Pulsa la nueva tecla. B cancela. Tab, Enter y Esc se reservan para los menús.":"Pulsa la nueva tecla. Esc cancela. Tab, Enter y Esc se reservan para los menús.",Controls);
                    rebind=binding.action;rebindFrame=Time.frameCount;
                });
                controlActionLabels.Add(new KeyValuePair<string,Text>(binding.action,b.GetComponentInChildren<Text>()));
                if(i==0)Focus(b);
            }
            Button(page,"Restaurar controles",66,580,560,48,()=>Confirm("¿Restaurar los controles?","Se recuperarán las teclas iniciales.",()=>{Game.Settings.bindings=GameSettings.Defaults();PersistSettings();Controls();},Controls,"Restaurar"));
        }
        private void DisplaySettings()
        {
            Begin("display","PANTALLA","Pantalla completa usa la resolución nativa. Los tamaños de abajo se aplican al modo ventana.",()=>Settings(returnSettings));
            var s=Game.Settings;
            Focus(Button(page,s.fullscreen?"Cambiar a ventana":"Cambiar a pantalla completa",190,180,900,60,()=>TryDisplay(s.width,s.height,!s.fullscreen)));
            var resolutions=new[]{new Vector2Int(1280,720),new Vector2Int(1600,900),new Vector2Int(1920,1080)};
            for(int i=0;i<resolutions.Length;i++) { var r=resolutions[i];Button(page,r.x+" × "+r.y,190,265+i*70,900,54,()=>TryDisplay(r.x,r.y,false),r.x<=Display.main.systemWidth&&r.y<=Display.main.systemHeight); }
            Button(page,"Sincronización vertical: "+(s.vsync?"Sí":"No"),190,500,900,54,()=>{s.vsync=!s.vsync;s.Apply();PersistSettings();DisplaySettings();});
        }
        private void TryDisplay(int width,int height,bool full)
        {
            oldDisplay=JsonUtility.FromJson<GameSettings>(JsonUtility.ToJson(Game.Settings));
            Game.Settings.width=width;Game.Settings.height=height;Game.Settings.fullscreen=full;Game.Settings.Apply(true);displayUntil=Time.unscaledTime+15;
            Confirm("¿Conservar estos ajustes?","",()=>{oldDisplay=null;PersistSettings();DisplaySettings();},RevertDisplay,"Conservar");
            displayTimer=Label(page,"",180,330,920,50,24,TextAnchor.MiddleCenter);
        }
        private void RevertDisplay()
        {
            if(oldDisplay==null)return;
            Game.Settings.width=oldDisplay.width;Game.Settings.height=oldDisplay.height;Game.Settings.fullscreen=oldDisplay.fullscreen;oldDisplay=null;Game.Settings.Apply(true);DisplaySettings();
        }
        private void PersistSettings() { if(!Game.Settings.Save(Game.DataDirectory,out string error)) Toast(error); }
        public void Confirm(string title,string message,Action yes,Action no,string confirm="Confirmar")
        {
            Begin("confirm",title,"",no); Box(page,130,180,1020,350,Panel);
            Label(page,message,180,210,920,180,22,TextAnchor.MiddleCenter);
            Button(page,confirm,230,430,380,60,yes);
            Focus(Button(page,"Cancelar",670,430,380,60,no));
        }
        public void Message(string message)
        {
            afterMessage=Game.Data==null?(Action)MainMenu:Game.Data.healthQuarters<=0?Death:Pause;
            Begin("error","NO SE COMPLETÓ LA ACCIÓN","",afterMessage);
            Label(page,message,110,220,1060,220,23,TextAnchor.MiddleCenter);
            Focus(Button(page,"Volver",400,500,480,60,afterMessage));
        }
        public void Death()
        {
            Begin("death","LA AVENTURA CONTINÚA",Game.IsTrial?"+15 segundos. Reintentar conserva el reloj y recupera el último checkpoint del reto.":"Has perdido todos los corazones. Puedes cargar un guardado para volver a intentarlo.",Game.ToMenu);
            Focus(Button(page,Game.IsTrial?"Reintentar checkpoint":"Reintentar último guardado",300,250,680,64,Game.Retry));
            Button(page,"Elegir otro guardado",300,340,680,64,()=>History(Death),!Game.IsPractice&&!Game.IsTrial&&Game.Store.HasRecords);
            Button(page,"Volver al menú",300,430,680,64,Game.ToMenu);
        }
        public void Loading() { Begin("loading","JUAN CAPI","Cargando la aventura…"); }
        public void Toast(string value) { toast.text=value;toastUntil=Time.unscaledTime+3.5f;toastRoot.SetAsLastSibling(); }
        public void Prompt(string value) { if(prompt!=null)prompt.text=value; }
        private void Quit()
        {
            PersistSettings();
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
            #else
            Application.Quit();
            #endif
        }
        private void Thumbnail(Transform parent,SaveRecord r,float x,float y,float width,float height)
        {
            Texture texture=Resources.Load<Texture2D>("Foundation/MenuForest");
            if(!string.IsNullOrEmpty(r.thumbnail))try{var t=new Texture2D(2,2);if(t.LoadImage(Convert.FromBase64String(r.thumbnail))){thumbnails.Add(t);texture=t;}else Destroy(t);}catch{}
            var image=Rect("Vista",parent,x,y,width,height).gameObject.AddComponent<RawImage>();image.texture=texture;image.raycastTarget=false;
        }
        private RectTransform Rect(string name,Transform parent,float x,float y,float width,float height)
        {
            var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var rt=go.GetComponent<RectTransform>();
            rt.anchorMin=rt.anchorMax=new Vector2(0,1);rt.pivot=new Vector2(0,1);rt.anchoredPosition=new Vector2(x,-y);rt.sizeDelta=new Vector2(width,height);return rt;
        }
        private Image Box(Transform parent,float x,float y,float w,float h,Color color)
        {var image=Rect("Panel",parent,x,y,w,h).gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;if(w>=100&&h>=45&&w<1280)AdventureFrame.Add(image.rectTransform);return image;}
        private Text Label(Transform parent,string value,float x,float y,float w,float h,int size,TextAnchor alignment=TextAnchor.UpperLeft,Color? color=null)
        {
            var text=Rect("Texto",parent,x,y,w,h).gameObject.AddComponent<Text>();text.font=font;text.text=value;
            text.fontSize=Mathf.RoundToInt(size*(Game.Settings?.uiScale??1));text.color=color??Color.white;text.alignment=alignment;
            text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Truncate;text.raycastTarget=false;return text;
        }
        private Button Button(Transform parent,string text,float x,float y,float w,float h,Action action,bool enabled=true)
        {
            var rt=Rect(text.Length>0?text:"Registro",parent,x,y,w,h);var image=rt.gameObject.AddComponent<Image>();image.color=Panel;AdventureFrame.Add(rt);
            var b=rt.gameObject.AddComponent<Button>();b.targetGraphic=image;b.interactable=enabled;
            var nav=b.navigation;nav.mode=Navigation.Mode.Automatic;b.navigation=nav;
            var colors=b.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(.55f,.95f,.87f);colors.selectedColor=new Color(.6f,.95f,.85f);colors.pressedColor=Gold;colors.disabledColor=new Color(.4f,.5f,.5f,.5f);b.colors=colors;
            Label(rt,text,16,0,w-32,h,20,TextAnchor.MiddleCenter,enabled?Color.white:new Color(.48f,.6f,.6f));
            var accent=Box(rt,0,0,4,h,Gold);accent.gameObject.SetActive(false);rt.gameObject.AddComponent<SelectionAccent>().indicator=accent.gameObject;
            b.onClick.AddListener(()=>{CampaignAudio.Play(text.Contains("Cancelar")||text.Contains("Volver")?"cancel":"confirm",true);action?.Invoke();});return b;
        }
        private void Slider(string title,float value,float y,Action<float> action)
        {
            var label=Label(page,title+"   "+Mathf.RoundToInt(value*100)+" %",66,y,430,42,22);
            var rt=Rect(title,page,525,y+8,650,30);var slider=rt.gameObject.AddComponent<Slider>();
            var track=Box(rt,0,0,650,30,new Color(.17f,.3f,.32f));track.raycastTarget=true;
            var fillArea=Rect("Relleno",rt,12,10,626,10);
            var fill=Box(fillArea,0,0,0,0,Cyan);fill.rectTransform.anchorMin=Vector2.zero;fill.rectTransform.anchorMax=Vector2.one;fill.rectTransform.offsetMin=fill.rectTransform.offsetMax=Vector2.zero;
            var handleArea=Rect("Recorrido",rt,12,0,626,30);
            var handle=Box(handleArea,0,0,24,0,Gold);handle.rectTransform.anchorMin=Vector2.zero;handle.rectTransform.anchorMax=new Vector2(0,1);handle.rectTransform.pivot=new Vector2(.5f,.5f);handle.rectTransform.anchoredPosition=Vector2.zero;handle.raycastTarget=true;
            slider.fillRect=fill.rectTransform;slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;
            var nav=slider.navigation;nav.mode=Navigation.Mode.Automatic;slider.navigation=nav;slider.value=value;
            slider.onValueChanged.AddListener(v=>{action(v);label.text=title+"   "+Mathf.RoundToInt(v*100)+" %";});
        }
        private Selectable FirstSelectable()
        {
            if(page==null) return null;
            var all=page.GetComponentsInChildren<Selectable>().Where(s=>s.interactable&&s.gameObject.activeInHierarchy).ToList();
            // Prioriza la primera opcion interactuable que no sea Volver, salvo que sea la unica
            return all.FirstOrDefault(s=>!s.name.StartsWith("Volver"))??all.FirstOrDefault();
        }
        private void Focus(Selectable selectable)
        {
            if(selectable==null||!selectable.interactable||!selectable.gameObject.activeInHierarchy) selectable=FirstSelectable();
            if(selectable!=null&&events!=null)
            {
                if(events.currentSelectedGameObject==selectable.gameObject) events.SetSelectedGameObject(null);
                events.SetSelectedGameObject(selectable.gameObject);
            }
        }
        // Navegacion de menus con mando: stick/cruceta, recuperacion de foco y boton A (aceptar)
        private void UpdateMenuNavigation()
        {
            if(page==null) return;
            var cur=events!=null?events.currentSelectedGameObject:null;
            var curSel=cur!=null?cur.GetComponent<Selectable>():null;
            bool invalidFocus=cur==null||!cur.activeInHierarchy||!cur.transform.IsChildOf(page)||curSel==null||!curSel.interactable;
            // Garantiza foco siempre en un elemento interactuable visible de la página actual
            if(invalidFocus)
            {
                Focus(FirstSelectable());
                cur=events!=null?events.currentSelectedGameObject:null;
                curSel=cur!=null?cur.GetComponent<Selectable>():null;
            }
            var pad=UnityEngine.InputSystem.Gamepad.current;
            if(pad==null||cur==null||curSel==null) return;
            // Aceptar con buttonSouth (A) solo cuando no se espera soltar de la pantalla anterior
            if(!waitConfirmRelease&&pad.buttonSouth.wasPressedThisFrame)
            {
                var btn=cur.GetComponent<Button>();
                if(btn!=null&&btn.interactable) btn.onClick.Invoke();
                else ExecuteEvents.Execute(cur,new BaseEventData(events),ExecuteEvents.submitHandler);
                return;
            }
            var stick=pad.leftStick.ReadValue(); var dpad=pad.dpad;
            int x=stick.x>MenuNavDeadzone||dpad.right.isPressed?1:(stick.x<-MenuNavDeadzone||dpad.left.isPressed?-1:0);
            int y=stick.y>MenuNavDeadzone||dpad.up.isPressed?1:(stick.y<-MenuNavDeadzone||dpad.down.isPressed?-1:0);
            bool moving=x!=0||y!=0;
            if(moving)
            {
                bool isNew=(x!=(int)lastNavDir.x||y!=(int)lastNavDir.y);
                if(isNew||Time.unscaledTime>=nextNavTime)
                {
                    nextNavTime=Time.unscaledTime+(isNew?MenuNavInitialDelay:MenuNavRepeatDelay);
                    lastNavDir=new Vector2(x,y);
                    if(curSel is Slider slider&&x!=0&&Mathf.Abs(x)>=Mathf.Abs(y))
                    {
                        if(slider.interactable) slider.value=Mathf.Clamp(slider.value+x*MenuSliderStep,slider.minValue,slider.maxValue);
                        return;
                    }
                    Selectable next=null;
                    if(Mathf.Abs(y)>=Mathf.Abs(x)&&y!=0)
                    {
                        if(y>0) next=curSel.FindSelectableOnUp();
                        else if(y<0) next=curSel.FindSelectableOnDown();
                    }
                    else if(x!=0)
                    {
                        if(x<0) next=curSel.FindSelectableOnLeft();
                        else if(x>0) next=curSel.FindSelectableOnRight();
                    }
                    if(next==null)
                    {
                        if(x>0) next=curSel.FindSelectableOnRight();
                        else if(x<0) next=curSel.FindSelectableOnLeft();
                        else if(y>0) next=curSel.FindSelectableOnUp();
                        else if(y<0) next=curSel.FindSelectableOnDown();
                    }
                    if(next==null) next=FindFallbackSelectable(curSel,x,y);
                    if(next!=null&&next.interactable&&next.gameObject.activeInHierarchy) Focus(next);
                }
            }
            else lastNavDir=Vector2.zero;
        }
        // Fallback espacial si la navegacion automatica de uGUI no encuentra candidato en columnas o distribuciones irregulares
        private Selectable FindFallbackSelectable(Selectable from,int dirX,int dirY)
        {
            if(page==null||from==null) return null;
            var all=page.GetComponentsInChildren<Selectable>();
            Vector3 fromPos=from.transform.position;
            Selectable best=null;
            float bestScore=float.MaxValue;
            for(int i=0;i<all.Length;i++)
            {
                var cand=all[i];
                if(cand==from||!cand.interactable||!cand.gameObject.activeInHierarchy) continue;
                Vector3 diff=cand.transform.position-fromPos;
                if(dirY>0&&diff.y<=0.05f) continue;
                if(dirY<0&&diff.y>=-0.05f) continue;
                if(dirX>0&&diff.x<=0.05f) continue;
                if(dirX<0&&diff.x>=-0.05f) continue;
                float score;
                if(dirY!=0&&dirX==0) score=Mathf.Abs(diff.y)+Mathf.Abs(diff.x)*1.5f;
                else if(dirX!=0&&dirY==0) score=Mathf.Abs(diff.x)+Mathf.Abs(diff.y)*1.5f;
                else score=Mathf.Abs(diff.x)+Mathf.Abs(diff.y);
                if(score<bestScore){bestScore=score;best=cand;}
            }
            return best;
        }
        private static string LocalDate(string utc)=>DateTime.TryParse(utc,out DateTime date)?date.ToLocalTime().ToString("dd/MM/yyyy HH:mm"):"Fecha desconocida";
        public static string FormatTime(double seconds)=>TimeSpan.FromSeconds(Math.Min(seconds,TimeSpan.MaxValue.TotalSeconds-1)).ToString(@"hh\:mm\:ss");
        private const string TransitionMansionSceneId="LaMansion"; // Escena de destino tras superar MinerTown
        private const string TransitionMansionCheckpointId="CP_X01"; // Checkpoint inicial en La Mansión
        private const string TransitionMansionRegionName="La Mansión"; // Nombre visible de la región de La Mansión
        private const float TransitionMansionSpawnX=2f; // Coordenada X de aparición en CP_X01
        private const float TransitionSafeGroundY=0.08f; // Coordenada Y de apoyo en suelo seguro
        private const string MineResultsTitle="MINERTOWN SUPERADO"; // Título de la pantalla de resultados del nivel de la mina
        private const string MineResultsSubtitle="El paso superior conduce hacia La Mansión."; // Subtítulo narrativo adaptado al destino
        private const string MineResultsExplorePrompt="Tu progreso está guardado. Puedes volver a explorar MinerTown."; // Pista de guardado y exploración
        private const string MineResultsTravelLabel="Ir a La Mansión"; // Texto del botón de viaje hacia el siguiente mapa
        private const string MineResultsExploreLabel="Explorar"; // Texto del botón para permanecer explorando el nivel actual
        private const string MineResultsMenuLabel="Menú principal"; // Texto del botón para regresar al menú inicial
        private const float ResultsButtonWidth=300f; // Ancho estándar de botones de fin de nivel
        private const float ResultsButtonHeight=62f; // Alto estándar de botones de fin de nivel
        private const float ResultsButtonY=575f; // Posición Y estándar de los tres botones de fin de nivel
        private const float ResultsNextButtonX=170f; // Posición X del botón para avanzar al siguiente mapa
        private const float ResultsExploreButtonX=490f; // Posición X del botón para continuar explorando
        private const float ResultsMenuButtonX=810f; // Posición X del botón para volver al menú principal
        private const float ResultsClockX=375f; // Posición X del icono de reloj de resultados
        private const float ResultsClockY=333f; // Posición Y del reloj de resultados
        private const float ResultsClockSize=46f; // Tamaño del icono de reloj en resultados
        private const float ResultsClockLabelX=443f; // Posición X del texto de tiempo registrado
        private const float ResultsClockLabelY=332f; // Posición Y del texto de tiempo registrado
        private const float ResultsClockLabelWidth=460f; // Ancho del texto de tiempo registrado
        private const float ResultsClockLabelHeight=60f; // Alto del texto de tiempo registrado
        private const int ResultsClockFontSize=40; // Tamaño de fuente del tiempo de nivel
        private const float ResultsCrateX=370f; // Posición X del icono de cofres/secretos
        private const float ResultsCrateY=420f; // Posición Y del icono de cofres/secretos
        private const float ResultsRecordX=650f; // Posición X del icono de registros
        private const float ResultsRecordY=420f; // Posición Y del icono de registros
        private const float ResultsItemSize=50f; // Tamaño de los iconos de cofres y registros
        private const float ResultsItemLabelWidth=160f; // Ancho de etiquetas numéricas de objetos
        private const float ResultsItemLabelHeight=36f; // Alto de etiquetas numéricas de objetos
        private const int ResultsItemFontSize=23; // Tamaño de fuente para el conteo de objetos
        private const float ResultsPromptX=200f; // Posición X del aviso de guardado
        private const float ResultsPromptY=500f; // Posición Y del aviso de guardado
        private const float ResultsPromptWidth=880f; // Ancho del aviso de guardado
        private const float ResultsPromptHeight=48f; // Alto del aviso de guardado
        private const int ResultsPromptFontSize=20; // Tamaño de fuente del aviso de guardado
        private const float ResultsMapFirstX=246f; // Posición X del icono de MinerTown en el mapa de progreso
        private const float ResultsMapFirstY=190f; // Posición Y del icono de MinerTown en el mapa
        private const float ResultsMapCheckX=350f; // Posición X del check de nivel completado
        private const float ResultsMapCheckY=216f; // Posición Y del check de nivel completado
        private const float ResultsMapArrowX=470f; // Posición X de la flecha hacia el siguiente mapa
        private const float ResultsMapArrowY=215f; // Posición Y de la flecha hacia el siguiente mapa
        private const float ResultsMapSecondX=580f; // Posición X del icono de La Mansión en el mapa
        private const float ResultsMapSecondY=190f; // Posición Y del icono de La Mansión en el mapa
        private const float ResultsMapRegionSize=88f; // Tamaño de los iconos de región en el diagrama
        private const float ResultsMapCheckSize=46f; // Tamaño del icono de marca de verificación
        private const float ResultsMapArrowSize=40f; // Tamaño de la flecha de ruta
        private const float ResultsRewardX=850f; // Posición X del icono de recompensa del nivel
        private const float ResultsRewardY=172f; // Posición Y del icono de recompensa del nivel
        private const float ResultsRewardSize=120f; // Tamaño del icono de recompensa del nivel
        private const float ResultsFirstButtonX=ResultsNextButtonX,ResultsSecondButtonX=ResultsExploreButtonX,ResultsThirdButtonX=ResultsMenuButtonX; // Orden de los tres botones de fin de nivel
        private const float ResultsCrateLabelX=ResultsCrateX+ResultsItemSize+10,ResultsCrateLabelY=ResultsCrateY+7; // Conteo de secretos junto a su icono
        private const float ResultsRecordLabelX=ResultsRecordX+ResultsItemSize+10,ResultsRecordLabelY=ResultsRecordY+7; // Conteo de registros junto a su icono
        private const string ResultsRewardIconKey="dash"; // Icono de recompensa representativa del nivel (doble salto)
        public bool ExecuteFruitUse()
        {
            if(Game?.Data==null||!Game.CanPlay)return false;
            var d=Game.Data;
            if(d.fruit<=0){CampaignAudio.Play("cancel",true);Toast("Sin fruta medicinal");return false;}
            if(d.healthQuarters>=d.MaximumHealth){CampaignAudio.Play("cancel",true);Toast("Salud al máximo");return false;}
            if(d.Use("fruit")){CampaignAudio.Play("confirm",true);Toast("Fruta medicinal: salud restaurada");Game.NotifyChanged();return true;}
            return false;
        }
        public void MineResults()
        {
            if(Game.IsTrial){Game.CompleteTrial();return;}
            var d=Game.Data;
            Begin("chapter",MineResultsTitle,MineResultsSubtitle,Play);
            Symbol(page,SymbolGraphic.Shape.Factory,ResultsMapFirstX,ResultsMapFirstY,ResultsMapRegionSize,Gold);
            Symbol(page,SymbolGraphic.Shape.Check,ResultsMapCheckX,ResultsMapCheckY,ResultsMapCheckSize,Cyan);
            Symbol(page,SymbolGraphic.Shape.Arrow,ResultsMapArrowX,ResultsMapArrowY,ResultsMapArrowSize,Gold);
            Symbol(page,SymbolGraphic.Shape.Factory,ResultsMapSecondX,ResultsMapSecondY,ResultsMapRegionSize,Cyan);
            Icon(page,ResultsRewardIconKey,ResultsRewardX,ResultsRewardY,ResultsRewardSize,ResultsRewardSize);
            Symbol(page,SymbolGraphic.Shape.Clock,ResultsClockX,ResultsClockY,ResultsClockSize,Cyan);
            Label(page,FormatTime(d.mineSeconds),ResultsClockLabelX,ResultsClockLabelY,ResultsClockLabelWidth,ResultsClockLabelHeight,ResultsClockFontSize,TextAnchor.MiddleLeft,Gold);
            Icon(page,"crate",ResultsCrateX,ResultsCrateY,ResultsItemSize,ResultsItemSize);
            Label(page,d.collected.FindAll(id=>id.StartsWith("SEC_M")&&id.EndsWith("_GOLD")).Count+" / 3",ResultsCrateLabelX,ResultsCrateLabelY,ResultsItemLabelWidth,ResultsItemLabelHeight,ResultsItemFontSize);
            Icon(page,"record",ResultsRecordX,ResultsRecordY,ResultsItemSize,ResultsItemSize);
            Label(page,d.records.FindAll(id=>id=="REC_M01"||id=="REC_M02").Count+" / 2",ResultsRecordLabelX,ResultsRecordLabelY,ResultsItemLabelWidth,ResultsItemLabelHeight,ResultsItemFontSize);
            Label(page,MineResultsExplorePrompt,ResultsPromptX,ResultsPromptY,ResultsPromptWidth,ResultsPromptHeight,ResultsPromptFontSize,TextAnchor.MiddleCenter);
            Focus(Button(page,MineResultsTravelLabel,ResultsFirstButtonX,ResultsButtonY,ResultsButtonWidth,ResultsButtonHeight,()=>Game.Travel(TransitionMansionSceneId,TransitionMansionCheckpointId,TransitionMansionRegionName,new Vector3(TransitionMansionSpawnX,TransitionSafeGroundY,0),true)));
            Button(page,MineResultsExploreLabel,ResultsSecondButtonX,ResultsButtonY,ResultsButtonWidth,ResultsButtonHeight,Play);
            Button(page,MineResultsMenuLabel,ResultsThirdButtonX,ResultsButtonY,ResultsButtonWidth,ResultsButtonHeight,Game.ToMenu);
        }
    }
}
