using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
namespace JuanCapi.Editor
{
    public static class MansionBuilder
    {
        private const string StreetScenePath="Assets/Scenes/LaMansion.unity"; // Escena de la calle nocturna y entrada a La Mansión
        private const string ArenaScenePath="Assets/Scenes/MansionArena.unity"; // Escena interior del salón y arena final de Las Capatazas
        private const string MinerTownScenePath="Assets/Scenes/MinerTown.unity"; // Escena previa tras la cual se insertan LaMansion y MansionArena
        private const string StreetBgFolder="Assets/Art/Mansion/Calle/Fondos"; // Carpeta de fondos de la calle nocturna
        private const string StreetBgAssetPath="Assets/Art/Mansion/Calle/Fondos/calle_espejo.png"; // Fondo espejado de la calle nocturna (2048x434)
        private const string FacadeAssetPath="Assets/Art/Mansion/Calle/Fondos/minertown_fachada.png"; // Fachada dibujada con escalera de alfombra roja (334x434)
        private const string StreetTileFolder="Assets/Art/Mansion/Calle/Tileset"; // Carpeta de losetas de la calle nocturna (balcones y señales)
        private const string MansionBgFolder="Assets/Art/Mansion/Mansion/Fondos"; // Carpeta de fondos del interior de la mansión
        private const string MansionBgAssetPath="Assets/Art/Mansion/Mansion/Fondos/mansion_espejo.png"; // Fondo espejado del salón interior (3200x672)
        private const string MansionTileFolder="Assets/Art/Mansion/Mansion/Tileset"; // Carpeta de losetas del interior (compuertas y detalles)
        private const string BackingAssetPath="Assets/Art/Campaign/Sprites/TerrainBacking.asset"; // Sprite sólido de respaldo si falta un asset
        private const string PlayerPhysicsMatPath="Assets/Resources/Campaign/Movimiento.physicsMaterial2D"; // Material sin fricción del jugador

        // Capas, órdenes de dibujo y parámetros generales
        private const int FloorLayer=3; // Capa física "floor" para suelo invisible, peldaños, balcones y muros
        private const int BaseBgOrder=-100; // Orden de dibujo del fondo espejado principal
        private const int ArchDecorOrder=-12; // Señales de checkpoint y columna de salida del epílogo
        private const int FacadeSpriteOrder=-10; // Fachada dibujada por delante del fondo (-100) y detrás del jugador (20+)
        private const int PlatformOrder=3; // Balcones elevados de un solo sentido en calle y plazoleta
        private const int GateOrder=8; // Compuertas físicas de la arena de Las Capatazas
        private const int PropOrder=12; // Detalles de escena en el diorama del epílogo
        private const int PickupOrder=24; // Recompensas flotantes por encima del terreno
        private const int HeartPieceCanvasOrder=25; // Canvas de piezas de corazón por encima del terreno

        // Geometría compartida (suelo base invisible en y=0)
        private const float FloorY=0f; // Altura base caminable alineada a la línea pisable de calle_espejo y mansion_espejo
        private const float GroundDepth=5f; // Grosor del collider invisible de suelo hacia abajo para evitar túneles físicos
        private const float GroundTileStep=2.5f; // Paso horizontal de repetición de losetas en balcones elevados
        private const float TileOverlap=0.03f; // Solapamiento mínimo para evitar rendijas subpíxel en balcones y compuertas
        private const float PlatformThickness=0.4f; // Grosor físico de balcones de un solo sentido
        private const float OneWaySurfaceArc=165f; // Ángulo del PlatformEffector2D (igual que MineBuilder)
        private const float WallThickness=0.6f; // Grosor físico de muros invisibles y compuertas
        private const float WallTileStep=1.5f; // Paso vertical al apilar tramos de compuerta
        private const float BoundaryHeight=30f; // Altura de los límites invisibles oeste y este

        // Límites y coordenadas de LaMansion (calle nocturna continua + fachada minertown_fachada)
        private const float StreetWestBoundaryX=-3.5f; // Límite oeste de la calle nocturna
        private const float StreetEastGroundEndX=126f; // Extensión del suelo invisible continuo bajo toda la fachada
        private const float StreetBgStartX=-14f; // Inicio con margen del fondo espejado de calle nocturna
        private const float StreetBgEndX=136f; // Fin con margen del fondo de calle cubriendo detrás de toda la fachada sin huecos

        // Fachada minertown_fachada.png (334x434, PPU 120) y peldaños invisibles sincronizados con el dibujo
        private const float FacadePxWidth=334f; // Ancho nativo en píxeles de minertown_fachada.png
        private const float FacadePxHeight=434f; // Alto nativo en píxeles de minertown_fachada.png
        private const float FacadeWalkPxFromTop=392f; // Línea pisable de la acera al pie de la alfombra roja (42 px desde abajo)
        private const float FacadeHeight=10.8f; // Altura en mundo: puerta de 2.89 u (~1.8x Juan) y letrero MINERTOWN completo en pantalla
        private const float FacadeWidth=FacadeHeight*(FacadePxWidth/FacadePxHeight); // Ancho proporcional exacto de la fachada (8.31 u)
        private const float FacadeLeftX=115.2f; // Borde izquierdo de la fachada (cubre x 115.20..123.51 en la zona 112-125)
        private const float FacadeDepthZ=1f; // Profundidad Z delante del fondo (5) y detrás del jugador (0)
        private const int FacadeStairStepCount=3; // Tres peldaños ascendentes de alfombra roja antes del rellano superior
        private const float FacadeStairStartPxX=112f; // Pie horizontal del primer peldaño rojo dibujado (desde el borde izquierdo)
        private const float FacadeLandingStartPxX=160f; // Inicio horizontal del rellano superior frente a la puerta
        private const float FacadeLandingEndPxX=213f; // Fin horizontal del rellano y umbral derecho de la puerta dibujada
        private const float FacadeLandingPxFromTop=331f; // Altura del rellano frente a la puerta medida desde arriba (1.52 u sobre y=0)
        private const float FacadeDoorStopPxX=176f; // Punto frente a la puerta donde Juan se detiene brevemente en la cinemática
        private const float FacadeDoorInsidePxX=192f; // Centro del umbral dibujado hacia el que camina Juan durante el fundido
        private const float FacadeDoorTopPxFromTop=215f; // Tope de las hojas de la puerta para ubicar la luz de la marquesina
        private const int FacadeLandingColliderSegments=2; // Segmentos <0.8 u del rellano para evitar barras artificiales de LevelContrast
        private const float EntranceTriggerOffsetX=-0.2f; // Desfase X del trigger justo al pie del primer peldaño dibujado
        private const float EntranceFallbackOffsetX=-0.5f; // Margen izquierdo de respaldo para disparar la cinemática aunque Juan salte alto
        private const float EntranceTriggerWidth=1.6f; // Ancho del trigger al pie de la escalera dibujada
        private const float EntranceTriggerHeight=7.5f; // Altura del trigger para impedir saltarlo por encima
        private const float FacadeFootLightOffsetX=-0.8f; // Desfase X del farol cálido al pie de la escalera dibujada
        private const float FacadeFootLightY=3.8f; // Altura del farol al pie de la fachada
        private const float FacadeFootLightIntensity=1.35f; // Intensidad del farol al pie de la fachada
        private const float FacadeFootLightInnerRadius=1.4f; // Radio interior del farol al pie de la fachada
        private const float FacadeFootLightOuterRadius=9.5f; // Radio exterior del farol al pie de la fachada
        private const float FacadeCarpetLightY=2.6f; // Altura de la luz cálida sobre la alfombra roja de la escalera
        private const float FacadeCarpetLightIntensity=1.15f; // Intensidad de la luz cálida sobre la alfombra roja
        private const float FacadeCarpetLightInnerRadius=1.2f; // Radio interior de la luz de alfombra
        private const float FacadeCarpetLightOuterRadius=7.5f; // Radio exterior de la luz de alfombra
        private const float FacadeMarqueeLightOffsetY=0.6f; // Altura sobre la puerta para la iluminación de la marquesina
        private const float FacadeMarqueeLightIntensity=1.5f; // Intensidad cálida de la marquesina sobre la puerta
        private const float FacadeMarqueeLightInnerRadius=1.8f; // Radio interior de la luz de marquesina
        private const float FacadeMarqueeLightOuterRadius=11f; // Radio exterior de la luz de marquesina

        // Límites y coordenadas de MansionArena (antesala 158-172 + arena compacta 172-196 + epílogo >=205)
        private const float ArenaWestBoundaryX=158f; // Muro oeste detrás del punto de entrada del jugador en MansionArena
        private const float ArenaEastBoundaryX=212f; // Límite este tras el disparador del epílogo
        private const float ArenaBgStartX=146f; // Inicio con margen del fondo interior de la mansión
        private const float ArenaBgEndX=226f; // Fin con margen del fondo interior cubriendo la salida y epílogo
        private const float ArenaEntranceX=172f; // Muro/compuerta izquierda de la arena de Las Capatazas (ancho total 24 u)
        private const float ArenaExitX=196f; // Muro/compuerta derecha de la arena de Las Capatazas (centro en x=184)
        private const float ArenaGateHeight=9f; // Altura de las compuertas de la arena (igual que MinerTown)
        private const float ArenaFruitX=168f; // Fruta medicinal previa al combate en la antesala (x 158-172)
        private const float ArenaFruitY=0.7f; // Altura de flotación de la fruta medicinal previa al jefe
        private const float ArenaPreGateLightX=169f; // Candelabro cálido junto al umbral previo a la compuerta de la arena
        private const float ArenaHallEntryLightY=5.2f; // Altura del candelabro sobre la entrada de la antesala
        private const float ArenaHallGateLightY=5.6f; // Altura del candelabro previo a la compuerta de la arena
        private const float ArenaHallLightInnerRadius=1.5f; // Radio interior de los candelabros de la antesala
        private const float ArenaHallLightOuterRadius=10f; // Radio exterior de los candelabros de la antesala
        private const float EpilogueDioramaX=240f; // Coordenada X del diorama del epílogo fuera del recorrido jugable

        // Fondos espejados alineados a la línea pisable y=0
        private const float StreetBgHeight=18f; // Altura en mundo de calle_espejo: cubre de y=-1.58 a y=+16.42 sin huecos
        private const float StreetBgPxHeight=434f; // Alto nativo en píxeles de calle_espejo.png
        private const float StreetBgWalkPxFromTop=396f; // Línea pisable de la acera en calle_espejo.png (38 px desde el borde inferior)
        private const float MansionBgHeight=18f; // Altura en mundo de mansion_espejo: cubre de y=-1.66 a y=+16.34 sin huecos
        private const float MansionBgPxHeight=672f; // Alto nativo en píxeles de mansion_espejo.png
        private const float MansionBgWalkPxFromTop=610f; // Línea pisable de mármol/alfombra en mansion_espejo.png (62 px desde abajo)
        private const float BgDepthZ=5f; // Profundidad Z de los fondos espejados detrás de la fachada y personajes
        private const float BgMinTileWidth=8f; // Ancho mínimo de seguridad por panel de fondo
        private const float BgSeamOverlap=0.04f; // Solape entre paneles espejados para eliminar cortes visibles
        private const float BgDefaultAspect=16f/9f; // Relación de aspecto de respaldo si falta un sprite válido

        // Iluminación URP 2D (atmósfera nocturna legible estilo Hollow Knight)
        private const float GlobalNightIntensity=0.72f; // Luz ambiental azulada suficiente para leer plataformas y enemigos
        private static readonly Color GlobalNightColor=new Color(0.68f,0.74f,0.92f,1f); // Tinte nocturno frío para calle y mansión
        private static readonly Color StreetLampColor=new Color(1f,0.82f,0.52f,1f); // Luz cálida ámbar de faroles callejeros
        private static readonly Color MansionChandelierColor=new Color(1f,0.78f,0.48f,1f); // Luz dorada de candelabros interiores y pórtico
        private static readonly Color CarpetAccentLightColor=new Color(1f,0.72f,0.45f,1f); // Luz cálida que destaca la alfombra roja nocturna
        private static readonly Color MoonExitColor=new Color(0.75f,0.88f,1f,1f); // Claro de luna en la salida del epílogo
        private static readonly Color NightSkyColor=new Color(0.06f,0.08f,0.14f,1f); // Color de fondo de cámara nocturno
        private const float LampLightIntensity=1.25f; // Intensidad de faroles y candelabros
        private const float LampInnerRadius=1.2f; // Radio interior cálido de luces puntuales
        private const float LampOuterRadius=8.5f; // Radio de alcance de luces puntuales
        private const float LampFalloff=0.55f; // Suavizado de caída de luz 2D

        // Parámetros del jugador (idénticos a MineBuilder)
        private const float PlayerScale=0.625f; // Escala estándar de Juan en campaña (cápsula 1.56 u de alto)
        private const float PlayerGravityScale=1.7f; // Gravedad inicial del Rigidbody2D
        private const float PlayerJumpForce=7.2f; // Fuerza de salto base serializada en PlayerController
        private const float PlayerGroundRay=0.2f; // Longitud del raycast de suelo
        private const float PlayerColliderOffsetY=1.25f; // Centro vertical de la cápsula del jugador
        private const float PlayerColliderWidth=1.65f; // Ancho de la cápsula del jugador
        private const float PlayerColliderHeight=2.5f; // Alto de la cápsula del jugador

        // Cámara inicial y puntos de control
        private const float CameraStartLookAheadX=2f; // Adelanto inicial de cámara a la derecha del punto de entrada
        private const float CameraStartY=4.1f; // Altura inicial de cámara alineada a MinFollowY para no mostrar borde bajo el suelo
        private const float CameraDepthZ=-10f; // Profundidad Z fija de la cámara ortográfica 2D
        private const float CheckpointWidth=1.8f; // Ancho del trigger de cada checkpoint
        private const float CheckpointHeight=6f; // Altura del trigger de cada checkpoint para activarse aunque salte
        private const float PickupRadius=0.42f; // Radio de recogida de objetos (igual que MineBuilder)

        // Puesto de mejoras (banco del refugio reutilizando MineProp y sprite "bench" antes del grupo del Élite)
        private const string StreetBenchName="Banco de La Mansión"; // Nombre del GameObject del puesto de mejoras en calle
        private const string StreetShelterId="MANSION"; // Identificador único de refugio para stock propio en CampaignData
        private const string BenchIconKey="bench"; // Clave compartida de sprite en CampaignArt y aviso de botón en HUD
        private const float StreetBenchX=82f; // Posición X en suelo y=0 junto a CP_X03 (x=84) y a la izquierda del Élite
        private const float StreetBenchY=0.6f; // Altura central del banco para apoyar su base en y=0 (igual que MineBuilder)
        private const float StreetBenchWidth=1.8f; // Ancho estándar del banco de mejoras (igual que MineBuilder)
        private const float StreetBenchHeight=1.1f; // Alto estándar del banco de mejoras (igual que MineBuilder)

        private static CampaignArt art;
        private static Transform root;
        private static Transform geometryRoot;
        private static Transform bgRoot;
        private static Transform lightsRoot;
        private static Transform enemiesRoot;
        private static Transform pickupsRoot;
        private static Transform checkpointsRoot;
        private static readonly List<MineProp> streetProps=new List<MineProp>();

        private sealed class TilePalette
        {
            public Sprite floor,wall,balcony,detail,beam,gate,stair;
        }

        [MenuItem("Juan Capi/Nivel 4/Construir La Mansión")]
        public static void Build()
        {
            art=CampaignArt.Current;
            var streetPalette=LoadPalette(StreetTileFolder,true);
            var mansionPalette=LoadPalette(MansionTileFolder,false);

            BuildStreetScene(streetPalette);
            BuildArenaScene(mansionPalette);
            RegisterInBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("LA MANSIÓN BUILT: LaMansion (suelo invisible continuo y=0, grupo Élite 88-109, fachada minertown_fachada 115.2-123.5 con escalera invisible, CP_X01..CP_X03) + MansionArena (suelo invisible y=0, antesala 158-172 con CP_X04 en 162 y fruta en 168, arena Capatazas 172-196 centro 184, epílogo >=205).");
        }

        // ---------- ESCENA 1: LA MANSIÓN · CALLE NOCTURNA ----------
        private static void BuildStreetScene(TilePalette streetPalette)
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            root=new GameObject("La Mansión · calle nocturna").transform;
            var level=root.gameObject.AddComponent<MansionLevel>();
            level.isArena=false;
            streetProps.Clear();
            CreateSceneGroups();

            BuildCamera(level,MansionLevel.CpEntranceX,MansionCamera.StreetWorldMinX,MansionCamera.StreetWorldMaxX);
            BuildGlobalLight();
            BuildMirroredBackground(StreetBgAssetPath,StreetBgFolder,"Calle nocturna",StreetBgStartX,StreetBgEndX,StreetBgHeight,StreetBgPxHeight,StreetBgWalkPxFromTop,null);
            BuildStreetZone(streetPalette);
            BuildCourtyardGuardians(streetPalette);
            BuildMansionEntranceFacade(level);
            BuildStreetCheckpoints(streetPalette);
            BuildStreetBench();
            level.props=streetProps.ToArray();
            CreatePlayer(MansionLevel.CpEntranceX);

            EditorSceneManager.SaveScene(scene,StreetScenePath);
        }

        // ---------- ESCENA 2: MANSION ARENA · SALÓN Y LAS CAPATAZAS ----------
        private static void BuildArenaScene(TilePalette mansionPalette)
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            root=new GameObject("La Mansión · salón de Las Capatazas").transform;
            var level=root.gameObject.AddComponent<MansionLevel>();
            level.isArena=true;
            CreateSceneGroups();

            BuildCamera(level,MansionLevel.CpPreArenaX,MansionCamera.ArenaWorldMinX,MansionCamera.ArenaWorldMaxX);
            BuildGlobalLight();
            BuildMirroredBackground(MansionBgAssetPath,MansionBgFolder,"Salón de la mansión",ArenaBgStartX,ArenaBgEndX,MansionBgHeight,MansionBgPxHeight,MansionBgWalkPxFromTop,MansionLevel.ArenaCenterX);
            BuildArenaHall(mansionPalette);
            BuildCapatazasArena(level,mansionPalette);
            BuildEpilogue(level,mansionPalette);
            CreateCheckpoint(MansionLevel.CpPreArenaId,MansionLevel.CpPreArenaX,MansionLevel.ArenaRegionName,mansionPalette.detail);
            level.props=Array.Empty<MineProp>();
            CreatePlayer(MansionLevel.CpPreArenaX);

            EditorSceneManager.SaveScene(scene,ArenaScenePath);
        }

        private static void CreateSceneGroups()
        {
            bgRoot=Group("Fondos");
            geometryRoot=Group("Escenario");
            lightsRoot=Group("Iluminación 2D");
            checkpointsRoot=Group("Puntos de control");
            pickupsRoot=Group("Recompensas");
            enemiesRoot=Group("Enemigos");
        }

        private static Transform Group(string name)
        {
            var go=new GameObject(name);
            go.transform.SetParent(root,false);
            return go.transform;
        }

        private static Sprite Backing=>AssetDatabase.LoadAssetAtPath<Sprite>(BackingAssetPath);

        private static void BuildCamera(MansionLevel level,float spawnX,float minX,float maxX)
        {
            var cam=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener),typeof(MansionCamera));
            cam.tag="MainCamera";
            cam.transform.position=new Vector3(spawnX+CameraStartLookAheadX,CameraStartY,CameraDepthZ);
            var camera=cam.GetComponent<Camera>();
            camera.orthographic=true;
            camera.orthographicSize=MansionCamera.DefaultOrthoSize;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=NightSkyColor;
            var view=cam.GetComponent<MansionCamera>();
            view.worldMinX=minX;
            view.worldMaxX=maxX;
            level.view=view;
        }

        private static void BuildGlobalLight()
        {
            var go=new GameObject("Luz global · noche");
            go.transform.SetParent(lightsRoot,false);
            var light=go.AddComponent<Light2D>();
            light.lightType=Light2D.LightType.Global;
            light.color=GlobalNightColor;
            light.intensity=GlobalNightIntensity;
        }

        private static void PointLight(string name,Vector2 pos,Color color,float intensity=LampLightIntensity,float inner=LampInnerRadius,float outer=LampOuterRadius)
        {
            var go=new GameObject(name);
            go.transform.SetParent(lightsRoot,false);
            go.transform.position=new Vector3(pos.x,pos.y,0f);
            var light=go.AddComponent<Light2D>();
            light.lightType=Light2D.LightType.Point;
            light.color=color;
            light.intensity=intensity;
            light.pointLightInnerRadius=inner;
            light.pointLightOuterRadius=outer;
            light.falloffIntensity=LampFalloff;
        }

        // ---------- ZONA 1 (LaMansion): CALLE NOCTURNA (x 0-84) ----------
        private static void BuildStreetZone(TilePalette p)
        {
            InvisibleWall("Límite oeste",StreetWestBoundaryX,FloorY-GroundDepth,BoundaryHeight);
            // Suelo invisible continuo y plano alineado a la acera dibujada en calle_espejo.png (y=0)
            InvisibleGround("Vereda invisible · calle continua",StreetWestBoundaryX,StreetEastGroundEndX,FloorY);

            // Balcones de un solo sentido para combate vertical y recompensas
            OneWayPlatform("Balcón · grupo mixto 1",25f,31f,2.6f,p.balcony);
            OneWayPlatform("Balcón alto · secreto 1",20f,24.5f,4.6f,p.balcony);
            OneWayPlatform("Balcón · grupo mixto 2",55f,61f,2.5f,p.balcony);
            OneWayPlatform("Balcón alto · secreto 2",61.5f,66f,4.9f,p.balcony);
            OneWayPlatform("Balcón · aproximación plazoleta",76.5f,81.5f,2.6f,p.balcony);

            // Recompensas en alturas
            Pickup("SEC_X01_GOLD","gold",25,21.5f,5.3f);
            Pickup("SEC_X01_SCRAP","scrap",5,23.2f,5.3f);
            Pickup("SEC_X02_GOLD","gold",25,62.4f,5.6f);
            Pickup("SEC_X02_PIECE","piece",1,63.8f,5.6f);
            Pickup("X02_FRUIT","fruit",1,65.1f,5.6f);

            // Enemigos de calle: 5 de pico + 3 dinamiteros (despejando x=84 para CP_X03 seguro)
            SpawnMiner(MinerEnemy.MinerKind.Pickaxe,16f,FloorY,11f,21f,"MINER_C01");
            SpawnMiner(MinerEnemy.MinerKind.Dynamiter,28f,2.6f,25.5f,30.5f,"MINER_C02");
            SpawnMiner(MinerEnemy.MinerKind.Pickaxe,27f,FloorY,23f,32f,"MINER_C03");
            SpawnMiner(MinerEnemy.MinerKind.Pickaxe,34f,FloorY,30f,37f,"MINER_C04");
            SpawnMiner(MinerEnemy.MinerKind.Dynamiter,58f,2.5f,55.5f,60.5f,"MINER_C05");
            SpawnMiner(MinerEnemy.MinerKind.Pickaxe,57f,FloorY,52f,65f,"MINER_C06");
            SpawnMiner(MinerEnemy.MinerKind.Dynamiter,79f,2.6f,77f,81f,"MINER_C07");
            SpawnMiner(MinerEnemy.MinerKind.Pickaxe,78.5f,FloorY,75.8f,81.8f,"MINER_C08");

            foreach(float lx in new[]{4f,18f,33f,50f,65f,84f})
                PointLight("Farol calle "+lx,new Vector2(lx,4.2f),StreetLampColor);
        }

        // ---------- ZONA 2 (LaMansion): PLAZOLETA GUARDIANA DEL ÉLITE (x 88-109) ----------
        private static void BuildCourtyardGuardians(TilePalette p)
        {
            // Balcón secreto previo a la plazoleta y dos balcones laterales para los dinamiteros guardianes
            OneWayPlatform("Balcón secreto · antesala plazoleta",86.5f,90.5f,4.6f,p.balcony);
            Pickup("SEC_X03_GOLD","gold",30,87.4f,5.3f);
            Pickup("SEC_X03_SCRAP","scrap",10,88.6f,5.3f);
            Pickup("X03_CELL","cell",1,89.8f,5.3f);

            OneWayPlatform("Balcón oeste · plazoleta",93f,97.5f,2.8f,p.balcony);
            OneWayPlatform("Balcón este · plazoleta",103f,107.5f,3.0f,p.balcony);

            // Grupo del Minero Élite trasladado desde el interior: 3 de pico + 2 dinamiteros + 1 Élite
            // Empiezan desde x=93.5 (>9 u respecto a CP_X03 en x=84) para que reaparecer en CP_X03 sea seguro.
            SpawnMiner(MinerEnemy.MinerKind.Pickaxe,93.5f,FloorY,89f,97f,"MINER_M01");
            SpawnMiner(MinerEnemy.MinerKind.Dynamiter,95.5f,2.8f,93.5f,97f,"MINER_M02");
            SpawnMiner(MinerEnemy.MinerKind.Pickaxe,98.5f,FloorY,94f,103f,"MINER_M03");
            SpawnMiner(MinerEnemy.MinerKind.Elite,102.5f,FloorY,96f,108.5f,"MINER_ELITE");
            SpawnMiner(MinerEnemy.MinerKind.Dynamiter,105.5f,3.0f,103.5f,107f,"MINER_M04");
            SpawnMiner(MinerEnemy.MinerKind.Pickaxe,107.5f,FloorY,102f,109.5f,"MINER_M05");

            foreach(float lx in new[]{96f,106f})
                PointLight("Farol plazoleta "+lx,new Vector2(lx,4.5f),StreetLampColor);
        }

        // ---------- ZONA 3 (LaMansion): FACHADA DIBUJADA minertown_fachada.png Y ESCALERA INVISIBLE ----------
        private static float FacadeWorldX(float pxX)=>FacadeLeftX+FacadeWidth*(pxX/FacadePxWidth);
        private static float FacadeWorldY(float pxFromTop)=>FloorY+FacadeHeight*((FacadeWalkPxFromTop-pxFromTop)/FacadePxHeight);

        private static void BuildMansionEntranceFacade(MansionLevel level)
        {
            var facadeRoot=new GameObject("Fachada y entrada de La Mansión").transform;
            facadeRoot.SetParent(geometryRoot,false);

            // Sprite minertown_fachada.png alineado con su línea de acera en y=0, delante del fondo y detrás del jugador
            var facadeSprite=LoadSingleSprite(FacadeAssetPath,FilterMode.Bilinear);
            if(facadeSprite!=null)
            {
                float bottomY=FacadeWorldY(FacadePxHeight);
                PlaceSpriteAligned("Fachada · minertown_fachada",facadeSprite,FacadeLeftX,bottomY,FacadeWidth,FacadeHeight,FacadeDepthZ,FacadeSpriteOrder,facadeRoot);
            }

            // Escalones invisibles (BoxCollider2D sin SpriteRenderer) siguiendo exactamente los peldaños rojos dibujados
            float stairStartX=FacadeWorldX(FacadeStairStartPxX);
            float landingStartX=FacadeWorldX(FacadeLandingStartPxX);
            float landingEndX=FacadeWorldX(FacadeLandingEndPxX);
            float landingTopY=FacadeWorldY(FacadeLandingPxFromTop);
            float stepWidth=(landingStartX-stairStartX)/FacadeStairStepCount;
            float stepRise=(landingTopY-FloorY)/(FacadeStairStepCount+1);

            var waypoints=new List<Vector3>{new Vector3(stairStartX,FloorY+MansionLevel.SafeFloorY,0f)};
            for(int i=0;i<FacadeStairStepCount;i++)
            {
                float left=stairStartX+i*stepWidth;
                float right=left+stepWidth;
                float topY=FloorY+(i+1)*stepRise;
                InvisibleGround("Peldaño invisible "+(i+1),left,right,topY,facadeRoot);
                waypoints.Add(new Vector3((left+right)*0.5f,topY+MansionLevel.SafeFloorY,0f));
            }

            // Rellano invisible frente a la puerta dividido en segmentos <0.8 u para no activar barras de LevelContrast
            float landingSegWidth=(landingEndX-landingStartX)/FacadeLandingColliderSegments;
            for(int s=0;s<FacadeLandingColliderSegments;s++)
            {
                float left=landingStartX+s*landingSegWidth;
                InvisibleGround("Rellano invisible "+(s+1),left,left+landingSegWidth,landingTopY,facadeRoot);
            }
            waypoints.Add(new Vector3(landingStartX,landingTopY+MansionLevel.SafeFloorY,0f));

            float doorStopX=FacadeWorldX(FacadeDoorStopPxX);
            float doorInsideX=FacadeWorldX(FacadeDoorInsidePxX);
            float doorTopY=FacadeWorldY(FacadeDoorTopPxFromTop);
            waypoints.Add(new Vector3(doorStopX,landingTopY+MansionLevel.SafeFloorY,0f));
            int pauseIndex=waypoints.Count-1;
            waypoints.Add(new Vector3(doorInsideX,landingTopY+MansionLevel.SafeFloorY,0f));

            // Luces teatrales en escalera y marquesina para resaltar la entrada nocturna
            PointLight("Farol entrada · pie",new Vector2(stairStartX+FacadeFootLightOffsetX,FacadeFootLightY),StreetLampColor,FacadeFootLightIntensity,FacadeFootLightInnerRadius,FacadeFootLightOuterRadius);
            PointLight("Brillo alfombra · escalera",new Vector2((stairStartX+doorStopX)*0.5f,FacadeCarpetLightY),CarpetAccentLightColor,FacadeCarpetLightIntensity,FacadeCarpetLightInnerRadius,FacadeCarpetLightOuterRadius);
            PointLight("Marquesina · puerta",new Vector2(doorInsideX,doorTopY+FacadeMarqueeLightOffsetY),MansionChandelierColor,FacadeMarqueeLightIntensity,FacadeMarqueeLightInnerRadius,FacadeMarqueeLightOuterRadius);

            // Límite físico este tras la puerta y trigger de cinemática al pie de la escalera dibujada
            InvisibleWall("Límite este · fachada",landingEndX,FloorY-GroundDepth,BoundaryHeight);

            float triggerX=stairStartX+EntranceTriggerOffsetX;
            var triggerGo=new GameObject("Trigger · entrada a la mansión");
            triggerGo.transform.SetParent(facadeRoot,false);
            triggerGo.transform.position=new Vector3(triggerX,FloorY,0f);
            var col=triggerGo.AddComponent<BoxCollider2D>();
            col.isTrigger=true;
            col.offset=new Vector2(0f,EntranceTriggerHeight*0.5f);
            col.size=new Vector2(EntranceTriggerWidth,EntranceTriggerHeight);
            var trigger=triggerGo.AddComponent<MansionEntranceTrigger>();
            trigger.stairWaypoints=waypoints.ToArray();
            trigger.doorPauseWaypointIndex=pauseIndex;
            trigger.fallbackTriggerX=stairStartX+EntranceFallbackOffsetX;
            level.entranceTrigger=trigger;
        }

        // ---------- CHECKPOINTS Y PUESTO DE MEJORAS EN LaMansion (CP_X01..CP_X03) ----------
        private static void BuildStreetCheckpoints(TilePalette street)
        {
            CreateCheckpoint(MansionLevel.CpEntranceId,MansionLevel.CpEntranceX,MansionLevel.StreetRegionName,street.detail);
            CreateCheckpoint(MansionLevel.CpMidStreetId,MansionLevel.CpMidStreetX,MansionLevel.StreetRegionName,street.detail);
            CreateCheckpoint(MansionLevel.CpMansionEntryId,MansionLevel.CpMansionEntryX,MansionLevel.StreetRegionName,street.detail);
        }

        private static void BuildStreetBench()
        {
            var go=new GameObject(StreetBenchName);
            go.transform.SetParent(geometryRoot,false);
            go.transform.position=new Vector3(StreetBenchX,StreetBenchY,0f);
            var prop=go.AddComponent<MineProp>();
            prop.kind=MinePropKind.Bench;prop.persistentId=StreetShelterId;prop.icon=BenchIconKey;
            streetProps.Add(prop);
            Picture("Arte",art!=null?art.Icon(BenchIconKey):null,Vector3.zero,new Vector2(StreetBenchWidth,StreetBenchHeight),PropOrder,go.transform);
        }

        // ---------- ESCENA 2 (MansionArena): SALÓN INTERIOR, ARENA Y EPÍLOGO ----------
        private static void BuildArenaHall(TilePalette p)
        {
            InvisibleWall("Límite oeste · puerta interior",ArenaWestBoundaryX,FloorY-GroundDepth,BoundaryHeight);
            // Suelo invisible continuo alineado al suelo de mármol/alfombra dibujado en mansion_espejo.png (y=0)
            InvisibleGround("Suelo invisible · salón y arena",ArenaWestBoundaryX,ArenaEastBoundaryX,FloorY);

            Pickup("X04_ARENA_FRUIT","fruit",1,ArenaFruitX,ArenaFruitY);

            // Candelabros cálidos en la antesala (x 158-172)
            PointLight("Candelabro antesala · entrada",new Vector2(MansionLevel.CpPreArenaX,ArenaHallEntryLightY),MansionChandelierColor,LampLightIntensity,ArenaHallLightInnerRadius,ArenaHallLightOuterRadius);
            PointLight("Candelabro antesala · umbral",new Vector2(ArenaPreGateLightX,ArenaHallGateLightY),MansionChandelierColor,LampLightIntensity,ArenaHallLightInnerRadius,ArenaHallLightOuterRadius);
        }

        private static void BuildCapatazasArena(MansionLevel level,TilePalette p)
        {
            var entranceGate=Gate("Capatazas · entrada",ArenaEntranceX,FloorY,ArenaGateHeight,p.gate);
            var exitGate=Gate("Capatazas · salida",ArenaExitX,FloorY,ArenaGateHeight,p.gate);
            CapatazasBuilder.Build(root,level,entranceGate,exitGate);

            // Iluminación teatral cálida sobre los tres palcos y el centro de la arena
            foreach(float ax in new[]{176f,184f,192f})
                PointLight("Candelabro arena "+ax,new Vector2(ax,7.4f),MansionChandelierColor,1.35f,2f,11f);
        }

        private static void BuildEpilogue(MansionLevel level,TilePalette p)
        {
            InvisibleWall("Límite este",ArenaEastBoundaryX,FloorY-GroundDepth,BoundaryHeight);
            DecorColumn("Salida final · columna",MansionLevel.EpilogueTriggerX,0f,7.5f,1.2f,p.wall);
            PointLight("Claro de luna · salida",new Vector2(MansionLevel.EpilogueTriggerX,3.6f),MoonExitColor,1.4f,1.8f,10f);

            var go=new GameObject("Epílogo · recuperación de la cuenca");
            go.transform.SetParent(root,false);
            go.transform.position=new Vector3(EpilogueDioramaX,0f,0f);
            level.epilogueRoot=go;
            if(art!=null)
            {
                Picture("Cuenca · semanas después",art.sierra,new Vector3(0f,2.2f,4f),new Vector2(45f,15f),BaseBgOrder,go.transform);
                for(int i=0;i<8;i++)Picture("Orilla en recuperación",art.terrain[0],new Vector3(-12f+i*3.5f,0f,0f),new Vector2(3.55f,1f),0,go.transform);
                Actor("Juan · epílogo",art.playerLand,art.playerPortrait,new Vector3(-5f,0.78f,0f),0.84f,go.transform);
                string[] allies={"Mara · epílogo","Tico · epílogo","Luma · epílogo"};
                for(int i=0;i<3;i++)Actor(allies[i],art.allyControllers[i],art.allies[i],new Vector3(-1f+i*3f,0f,0f),1f,go.transform);
                Picture("Residuos recogidos",art.Icon("crate"),new Vector3(7f,0.55f,0f),new Vector2(1.6f,1.1f),PropOrder,go.transform);
                Picture("Taller de recuperación",art.Icon("bench"),new Vector3(-8f,0.6f,0f),new Vector2(2f,1.2f),PropOrder,go.transform);
            }
            go.SetActive(false);
        }

        private static void CreateCheckpoint(string id,float x,string regionName,Sprite markerSprite)
        {
            var go=new GameObject("Checkpoint · "+id);
            go.transform.SetParent(checkpointsRoot,false);
            go.transform.position=new Vector3(x,FloorY,0f);
            var col=go.AddComponent<BoxCollider2D>();
            col.isTrigger=true;
            col.offset=new Vector2(0f,CheckpointHeight*0.5f);
            col.size=new Vector2(CheckpointWidth,CheckpointHeight);

            var spawn=new GameObject("Punto seguro").transform;
            spawn.SetParent(go.transform,false);
            spawn.localPosition=new Vector3(0f,MansionLevel.SafeFloorY,0f);

            var cp=go.AddComponent<CampaignCheckpoint>();
            cp.checkpointId=id;
            cp.region=regionName;
            cp.safeSpawn=spawn;

            if(markerSprite!=null)
                Picture("Señal · "+id,markerSprite,new Vector3(0f,1.1f,0f),new Vector2(0.85f,2.2f),ArchDecorOrder,go.transform);
        }

        // ---------- JUGADOR Y ENEMIGOS ----------
        private static void CreatePlayer(float spawnX)
        {
            var go=new GameObject("Juan",typeof(Rigidbody2D),typeof(CapsuleCollider2D));
            go.tag="Player";
            go.transform.position=new Vector3(spawnX,MansionLevel.SafeFloorY,0f);
            go.transform.localScale=new Vector3(PlayerScale,PlayerScale,1f);
            var rb=go.GetComponent<Rigidbody2D>();
            rb.gravityScale=PlayerGravityScale;
            rb.freezeRotation=true;
            rb.collisionDetectionMode=CollisionDetectionMode2D.Continuous;
            rb.interpolation=RigidbodyInterpolation2D.Interpolate;
            var c=go.GetComponent<CapsuleCollider2D>();
            c.offset=new Vector2(0f,PlayerColliderOffsetY);
            c.size=new Vector2(PlayerColliderWidth,PlayerColliderHeight);
            c.sharedMaterial=AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(PlayerPhysicsMatPath);
            var p=go.AddComponent<PlayerController>();
            p.layerSuelo=1<<FloorLayer;
            p.fuerzaSalto=PlayerJumpForce;
            p.longitudRaycast=PlayerGroundRay;
            if(art!=null)
            {
                var driver=go.AddComponent<PlayerArtDriver>();
                driver.Install(art);
            }
            go.AddComponent<SierraSword>();
            go.AddComponent<WeaponCombat>();
        }

        private static void SpawnMiner(MinerEnemy.MinerKind kind,float x,float y,float left,float right,string persistentId)
        {
            MinerFactory.Create(enemiesRoot,kind,new Vector3(x,y,0f),left,right,persistentId);
        }

        // ---------- CONSTRUCCIÓN DE GEOMETRÍA Y ARTE ----------
        private static void InvisibleGround(string name,float left,float right,float top,Transform parent=null)
        {
            float width=right-left,centerX=(left+right)*0.5f,height=Mathf.Max(GroundDepth,top-FloorY+GroundDepth);
            var go=new GameObject(name);
            go.transform.SetParent(parent??geometryRoot,false);
            go.transform.position=new Vector3(centerX,top-height*0.5f,0f);
            go.layer=FloorLayer;
            go.AddComponent<BoxCollider2D>().size=new Vector2(width,height);
        }

        private static void OneWayPlatform(string name,float left,float right,float top,Sprite sprite)
        {
            float width=right-left;
            var go=new GameObject(name);
            go.transform.SetParent(geometryRoot,false);
            go.transform.position=new Vector3((left+right)*0.5f,top-PlatformThickness*0.5f,0f);
            go.layer=FloorLayer;
            var box=go.AddComponent<BoxCollider2D>();
            box.size=new Vector2(width,PlatformThickness);
            box.usedByEffector=true;
            var effector=go.AddComponent<PlatformEffector2D>();
            effector.useOneWay=true;
            effector.useOneWayGrouping=true;
            effector.surfaceArc=OneWaySurfaceArc;
            for(float x=0f;x<width;x+=GroundTileStep)
            {
                float w=Mathf.Min(GroundTileStep,width-x);
                Picture("Tramo",sprite,new Vector3(x+w*0.5f-width*0.5f,0f,0f),new Vector2(w+TileOverlap,PlatformThickness+0.12f),PlatformOrder,go.transform);
            }
        }

        private static GameObject Gate(string name,float x,float bottom,float height,Sprite sprite)
        {
            var go=new GameObject(name);
            go.transform.SetParent(geometryRoot,false);
            go.transform.position=new Vector3(x,bottom,0f);
            go.layer=FloorLayer;
            var c=go.AddComponent<BoxCollider2D>();
            c.offset=Vector2.up*(height*0.5f);
            c.size=new Vector2(WallThickness,height);
            for(float y=0f;y<height;y+=WallTileStep)
            {
                float h=Mathf.Min(WallTileStep,height-y);
                var sr=Picture("Tramo de compuerta",sprite,new Vector3(0f,y+h*0.5f,0f),new Vector2(WallThickness+0.12f,h+TileOverlap),GateOrder,go.transform);
                sr.color=new Color(0.72f,0.64f,0.68f,1f);
            }
            return go;
        }

        private static void InvisibleWall(string name,float x,float bottom,float height)
        {
            var go=new GameObject(name);
            go.transform.SetParent(geometryRoot,false);
            go.transform.position=new Vector3(x,bottom,0f);
            go.layer=FloorLayer;
            var c=go.AddComponent<BoxCollider2D>();
            c.offset=Vector2.up*(height*0.5f);
            c.size=new Vector2(WallThickness,height);
        }

        private static void DecorColumn(string name,float x,float bottom,float height,float width,Sprite sprite)
        {
            var parent=new GameObject(name).transform;
            parent.SetParent(geometryRoot,false);
            parent.position=new Vector3(x,bottom,0f);
            for(float y=0f;y<height;y+=WallTileStep*2f)
            {
                float h=Mathf.Min(WallTileStep*2f,height-y);
                var sr=Picture("Fuste",sprite,new Vector3(0f,y+h*0.5f,0f),new Vector2(width,h+TileOverlap),ArchDecorOrder,parent);
                sr.color=new Color(0.62f,0.58f,0.64f,1f);
            }
        }

        private static void Pickup(string id,string item,int amount,float x,float y)
        {
            var go=new GameObject(id);
            go.transform.SetParent(pickupsRoot,false);
            go.transform.position=new Vector3(x,y,0f);
            var p=go.AddComponent<CampaignPickup>();
            p.persistentId=id;p.item=item;p.amount=amount;
            var c=go.AddComponent<CircleCollider2D>();
            c.isTrigger=true;c.radius=PickupRadius;
            if(item=="piece")
            {
                var icon=new GameObject("Pieza de corazón",typeof(RectTransform),typeof(Canvas));
                icon.transform.SetParent(go.transform,false);
                icon.transform.localScale=Vector3.one*0.012f;
                icon.GetComponent<RectTransform>().sizeDelta=new Vector2(48f,44f);
                var canvas=icon.GetComponent<Canvas>();
                canvas.renderMode=RenderMode.WorldSpace;
                canvas.sortingOrder=HeartPieceCanvasOrder;
                var heart=icon.AddComponent<HeartGraphic>();
                heart.quarters=1;heart.color=new Color(1f,0.3f,0.5f,1f);heart.raycastTarget=false;
            }
            else if(art!=null&&art.Icon(item)!=null)
            {
                Picture("Objeto",art.Icon(item),Vector3.zero,new Vector2(0.65f,0.65f),PickupOrder,go.transform).gameObject.AddComponent<FloatingArtwork>();
            }
        }

        private static AnimatedActor Actor(string name,RuntimeAnimatorController controller,Sprite sprite,Vector3 position,float scale,Transform parent=null)
        {
            var a=AnimatedActor.Create(name,parent??root,controller,sprite,scale);
            a.transform.localPosition=position;
            return a;
        }

        private static SpriteRenderer Picture(string name,Sprite sprite,Vector3 localPosition,Vector2 size,int order,Transform parent=null)
        {
            var go=new GameObject(name);
            go.transform.SetParent(parent??root,false);
            go.transform.localPosition=localPosition;
            var r=go.AddComponent<SpriteRenderer>();
            r.sprite=sprite;
            r.sortingOrder=order;
            if(sprite!=null&&sprite.bounds.size.x>0.0001f&&sprite.bounds.size.y>0.0001f)
                go.transform.localScale=new Vector3(size.x/sprite.bounds.size.x,size.y/sprite.bounds.size.y,1f);
            return r;
        }

        // Coloca cualquier sprite alineado exactamente a (leftX, bottomY) con tamaño (width, height), agnóstico a PPU y pivot.
        private static SpriteRenderer PlaceSpriteAligned(string name,Sprite sprite,float leftX,float bottomY,float width,float height,float depthZ,int order,Transform parent)
        {
            var go=new GameObject(name);
            go.transform.SetParent(parent??root,false);
            var r=go.AddComponent<SpriteRenderer>();
            r.sprite=sprite;
            r.sortingOrder=order;
            if(sprite!=null&&sprite.bounds.size.x>0.0001f&&sprite.bounds.size.y>0.0001f)
            {
                float sx=width/sprite.bounds.size.x;
                float sy=height/sprite.bounds.size.y;
                go.transform.localScale=new Vector3(sx,sy,1f);
                go.transform.localPosition=new Vector3(leftX-sprite.bounds.min.x*sx,bottomY-sprite.bounds.min.y*sy,depthZ);
            }
            else go.transform.localPosition=new Vector3(leftX+width*0.5f,bottomY+height*0.5f,depthZ);
            return r;
        }

        // ---------- CARGA DE ARTE (FONDOS EN ESPEJO ALINEADOS A y=0 Y TILESETS) ----------
        private static void BuildMirroredBackground(string assetPath,string fallbackFolder,string label,float startX,float endX,float bgHeight,float pxHeight,float walkPxFromTop,float? anchorCenterX)
        {
            var sprite=LoadSingleSprite(assetPath,FilterMode.Bilinear);
            if(sprite==null&&AssetDatabase.IsValidFolder(fallbackFolder))
            {
                var path=AssetDatabase.FindAssets("t:Texture2D",new[]{fallbackFolder})
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .OrderBy(p=>p,StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault(p=>!string.Equals(p,FacadeAssetPath,StringComparison.OrdinalIgnoreCase));
                if(!string.IsNullOrEmpty(path))sprite=LoadSingleSprite(path,FilterMode.Bilinear);
            }
            if(sprite==null&&art!=null&&art.mine!=null)sprite=art.mine;
            if(sprite==null)return;

            // Calcula el borde inferior del fondo para que la línea pisable dibujada coincida exactamente con FloorY (y=0)
            float realPxHeight=sprite.rect.height>0f?sprite.rect.height:pxHeight;
            float walkFractionFromBottom=(realPxHeight-walkPxFromTop)/realPxHeight;
            float bottomY=FloorY-bgHeight*walkFractionFromBottom;
            TileMirroredStrip(label+" · base",sprite,startX,endX,bottomY,bgHeight,BaseBgOrder,anchorCenterX);
        }

        private static void TileMirroredStrip(string name,Sprite sprite,float startX,float endX,float bottomY,float bgHeight,int sortingOrder,float? anchorCenterX)
        {
            var holder=new GameObject(name).transform;
            holder.SetParent(bgRoot,false);
            float aspect=sprite.bounds.size.y>0.0001f?sprite.bounds.size.x/sprite.bounds.size.y:BgDefaultAspect;
            float tileWidth=Mathf.Max(BgMinTileWidth,bgHeight*aspect);

            if(anchorCenterX.HasValue)
            {
                // Alinea el panel 0 simétricamente al centro solicitado y extiende a izquierda/derecha en espejo si hiciera falta
                float centerLeft=anchorCenterX.Value-tileWidth*0.5f;
                int minIdx=Mathf.FloorToInt((startX-centerLeft)/tileWidth);
                int maxIdx=Mathf.CeilToInt((endX-centerLeft)/tileWidth)-1;
                int seq=1;
                for(int idx=minIdx;idx<=maxIdx;idx++)
                {
                    float left=centerLeft+idx*tileWidth-BgSeamOverlap*0.5f;
                    var sr=PlaceSpriteAligned(name+" #"+seq++,sprite,left,bottomY,tileWidth+BgSeamOverlap,bgHeight,BgDepthZ,sortingOrder,holder);
                    sr.flipX=Mathf.Abs(idx)%2==1;
                }
                return;
            }

            float cursor=startX;
            int index=0;
            while(cursor<endX)
            {
                var sr=PlaceSpriteAligned(name+" #"+(index+1),sprite,cursor-BgSeamOverlap*0.5f,bottomY,tileWidth+BgSeamOverlap,bgHeight,BgDepthZ,sortingOrder,holder);
                sr.flipX=index%2==1;
                cursor+=tileWidth;
                index++;
            }
        }

        private static Sprite LoadSingleSprite(string path,FilterMode filter)
        {
            var importer=AssetImporter.GetAtPath(path) as TextureImporter;
            if(importer==null)return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            bool needsReimport=importer.textureType!=TextureImporterType.Sprite||importer.spriteImportMode!=SpriteImportMode.Single||importer.mipmapEnabled;
            if(needsReimport)
            {
                importer.textureType=TextureImporterType.Sprite;
                importer.spriteImportMode=SpriteImportMode.Single;
                importer.filterMode=filter;
                importer.wrapMode=TextureWrapMode.Clamp;
                importer.mipmapEnabled=false;
                importer.alphaIsTransparency=true;
                importer.maxTextureSize=4096;
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static TilePalette LoadPalette(string folder,bool street)
        {
            var sprites=new List<Sprite>();
            if(AssetDatabase.IsValidFolder(folder))
            {
                var paths=AssetDatabase.FindAssets("t:Texture2D",new[]{folder}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray();
                foreach(string path in paths)
                {
                    var importer=AssetImporter.GetAtPath(path) as TextureImporter;
                    if(importer!=null&&importer.textureType!=TextureImporterType.Sprite)
                    {
                        importer.textureType=TextureImporterType.Sprite;
                        importer.spriteImportMode=SpriteImportMode.Single;
                        importer.filterMode=FilterMode.Point;
                        importer.mipmapEnabled=false;
                        importer.alphaIsTransparency=true;
                        importer.textureCompression=TextureImporterCompression.Uncompressed;
                        importer.SaveAndReimport();
                    }
                    var loaded=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                    if(loaded.Length>0)sprites.AddRange(loaded);
                }
            }
            Sprite fallbackFloor=art!=null&&art.terrain!=null&&art.terrain.Length>8?art.terrain[8]:Backing;
            Sprite fallbackWall=art!=null&&art.terrain!=null&&art.terrain.Length>9?art.terrain[9]:Backing;
            Sprite fallbackDetail=art!=null&&art.terrain!=null&&art.terrain.Length>10?art.terrain[10]:fallbackWall;

            var palette=new TilePalette();
            if(street)
            {
                palette.floor=PickSprite(sprites,new[]{"vereda","suelo","piso","calle","adoquin","floor","ground","tile"},0,fallbackFloor);
                palette.wall=PickSprite(sprites,new[]{"muro","pared","piedra","ladrillo","subsuelo","wall","brick","stone"},1,palette.floor??fallbackWall);
                palette.balcony=PickSprite(sprites,new[]{"balcon","plataforma","baranda","cornisa","plat","ledge","reja"},2,palette.floor??fallbackFloor);
                palette.detail=PickSprite(sprites,new[]{"alcantarilla","rejilla","drenaje","sewer","grate","farol","lamp"},3,fallbackDetail);
                palette.beam=palette.balcony;
                palette.gate=palette.wall;
                palette.stair=palette.balcony;
            }
            else
            {
                palette.floor=PickSprite(sprites,new[]{"piso","suelo","alfombra","madera","marmol","floor","ground","tile"},0,fallbackFloor);
                palette.wall=PickSprite(sprites,new[]{"muro","pared","columna","pilar","wall","pillar"},1,palette.floor??fallbackWall);
                palette.balcony=PickSprite(sprites,new[]{"balcon","escalera","escalon","pasarela","plataforma","stair","ledge"},2,palette.floor??fallbackFloor);
                palette.stair=PickSprite(sprites,new[]{"escalera","escalon","stair","step","balcon","piso"},2,palette.balcony??fallbackFloor);
                palette.beam=PickSprite(sprites,new[]{"viga","tabla","roto","madera","beam","plank"},3,palette.balcony??fallbackFloor);
                palette.gate=PickSprite(sprites,new[]{"puerta","reja","compuerta","gate","door","muro"},4,palette.wall??fallbackWall);
                palette.detail=PickSprite(sprites,new[]{"candelabro","lampara","farol","antorcha","chandelier","lamp","decor"},5,fallbackDetail);
            }
            return palette;
        }

        private static Sprite PickSprite(List<Sprite> sprites,string[] keywords,int fallbackIndex,Sprite fallback)
        {
            if(sprites==null||sprites.Count==0)return fallback;
            foreach(string key in keywords)
            {
                var found=sprites.FirstOrDefault(s=>s!=null&&s.name.IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0);
                if(found!=null)return found;
            }
            return sprites[fallbackIndex%sprites.Count]??fallback;
        }

        private static void RegisterInBuildSettings()
        {
            var scenes=EditorBuildSettings.scenes
                .Where(s=>s!=null&&!string.Equals(s.path,StreetScenePath,StringComparison.OrdinalIgnoreCase)&&!string.Equals(s.path,ArenaScenePath,StringComparison.OrdinalIgnoreCase))
                .ToList();
            int minerIndex=scenes.FindIndex(s=>string.Equals(s.path,MinerTownScenePath,StringComparison.OrdinalIgnoreCase));
            var streetEntry=new EditorBuildSettingsScene(StreetScenePath,true);
            var arenaEntry=new EditorBuildSettingsScene(ArenaScenePath,true);
            if(minerIndex>=0)
            {
                scenes.Insert(minerIndex+1,streetEntry);
                scenes.Insert(minerIndex+2,arenaEntry);
            }
            else
            {
                scenes.Add(streetEntry);
                scenes.Add(arenaEntry);
            }
            EditorBuildSettings.scenes=scenes.ToArray();
        }
    }
}
