using System.Collections.Generic;
using JuanCapi;
using UnityEngine;

public class PlayerController : MonoBehaviour
{
    public float velocidad = 7f;
    public Animator animator;
    public float fuerzaSalto = 7f;
    public float fuerzaRebote = 5f;
    // Sensación estilo Hollow Knight (ajustable desde el Inspector).
    public float gravedadSubida = 3.2f; // Gravedad al ascender manteniendo presionado Saltar
    public float gravedadCaida = 4.6f; // Gravedad al descender
    public float gravedadCorte = 7f; // Gravedad al soltar Saltar durante la subida (salto variable corto)
    public float velocidadCaidaMax = 18f; // Límite de velocidad terminal de caída
    public float velocidadSalto = 13.5f; // Velocidad vertical inicial del salto
    public const float AttackDuration=.32f, SwingStart=.06f, SwingEnd=.22f;
    public float dashCooldown=.5f, dashDuration=.18f, dobleSaltoFactor=.92f;
    public int saltosAereos=1, dashesAereos=1;
    public float longitudRaycast = .25f;
    public LayerMask layerSuelo;

    // Constantes de respuesta de plataformas (coyote time y buffer de salto).
    private const float CoyoteDuration = 0.1f; // Margen para saltar tras dejar un borde
    private const float JumpBufferDuration = 0.12f; // Margen para memorizar Saltar justo antes de tocar suelo

    // Constantes de ataques direccionales, pogo y retroceso (estilo Hollow Knight).
    private const float SideHitOffsetX = 1.1f; // Alcance horizontal del centro de golpe lateral
    private const float SideHitOffsetY = 0.8f; // Altura del centro de golpe lateral desde los pies
    private const float SideHitWidth = 2.15f; // Ancho de la hitbox lateral de espada
    private const float SideHitHeight = 1.8f; // Alto de la hitbox lateral de espada
    private const float UpHitOffsetY = 1.95f; // Altura del centro de golpe hacia arriba desde los pies
    private const float DownHitOffsetY = -0.35f; // Desplazamiento vertical del golpe hacia abajo (generoso para pogo)
    private const float VerticalHitWidth = 1.9f; // Ancho de la hitbox en golpes arriba/abajo
    private const float VerticalHitHeight = 2.05f; // Alto de la hitbox en golpes arriba/abajo
    private const float SideSlashOffsetX = 1.05f; // Posición horizontal del efecto visual de tajo lateral
    private const float SideSlashOffsetY = 0.82f; // Posición vertical del efecto visual de tajo lateral
    private const float UpSlashOffsetY = 1.85f; // Posición vertical del efecto visual de tajo hacia arriba
    private const float DownSlashOffsetY = -0.25f; // Posición vertical del efecto visual de tajo hacia abajo
    private const float PogoBounceFactor = 0.8f; // Factor sobre velocidadSalto al rebotar en pogo
    private const float SideRecoilSpeed = 4.2f; // Velocidad de empuje hacia atrás al conectar un golpe lateral
    private const float SideRecoilDuration = 0.085f; // Duración breve del retroceso lateral sin trabar el control
    private const float SideRecoilInputWeight = 0.25f; // Influencia reducida del movimiento del jugador durante el retroceso
    private const float ProjectileHitPadding = 0.35f; // Margen extra para detectar proyectiles y picos rápidos con la espada
    private const float PressHeadHalfWidth = 1.15f; // Semiancho de la cabeza de la prensa industrial para hacer pogo
    private const float PressHeadHalfHeight = 0.7f; // Semialto de la cabeza de la prensa industrial para hacer pogo

    // Constantes de sensación de impacto con espada (GameFeel).
    private const float SwordHitstopSeconds = 0.05f; // Pausa breve al conectar la espada con un enemigo
    private const float SwordShakeAmplitude = 0.08f; // Sacudida pequeña de cámara al golpear un enemigo
    private const float SwordShakeDuration = 0.08f; // Duración de la sacudida al golpear un enemigo
    private const float PogoSparkShakeAmplitude = 0.05f; // Sacudida ligera al rebotar sobre proyectil o peligro
    private const float PogoSparkShakeDuration = 0.06f; // Duración de sacudida ligera en pogo no-enemigo
    private const float PogoSparkRadius = 0.45f; // Radio del pulso visual al rebotar en pogo

    // Constantes de Concentración (curación estilo alma de Hollow Knight).
    public const int FocusMax = 99; // Energía máxima de concentración (como el alma)
    public const int FocusGainPerHit = 11; // Energía ganada por cada golpe de espada a un enemigo
    public const int FocusHealCost = 33; // Energía consumida al completar una curación
    public const int FocusHealQuarters = 4; // Vida restaurada al concentrar (4 cuartos = 1 corazón)
    public const float FocusChannelDuration = 1.0f; // Tiempo continuo manteniendo Concentrar para curar
    private const float FocusPulseInterval = 0.28f; // Cadencia de anillos convergentes durante la carga
    private const float FocusGatherOffsetY = 0.78f; // Altura del torso donde convergen los anillos de concentración
    private const float FocusHealBurstRadius = 0.95f; // Radio del pulso luminoso al completar la curación
    private const float FocusHealFlashSeconds = 0.08f; // Destello breve del jugador al curarse
    private static readonly Color FocusHealColor = new Color(0.88f, 0.98f, 1f, 0.9f); // Color blanco-celeste de curación

    // Constantes de daño recibido, retroceso e invulnerabilidad (estilo Hollow Knight).
    private const float HurtStunDuration = 0.25f; // Duración breve de aturdimiento/retroceso antes de recuperar control
    private const float InvulnerabilityDuration = 1.05f; // Duración total de invulnerabilidad con parpadeo (~1 s)
    private const float RespawnStunDuration = 0.3f; // Pausa breve de seguridad al reaparecer tras caída
    private const float DamageHitstopSeconds = 0.12f; // Congelación clara de impacto al recibir daño
    private const float DamageShakeAmplitude = 0.25f; // Sacudida fuerte de cámara al recibir daño
    private const float DamageShakeDuration = 0.2f; // Duración de la sacudida al recibir daño
    private const float DamageFlashSeconds = 0.12f; // Duración del flash blanco del sprite al recibir daño
    private const float DamageKnockbackX = 7.5f; // Velocidad horizontal de retroceso alejándose de la fuente de daño
    private const float DamageKnockbackY = 6.2f; // Impulso vertical de retroceso al recibir daño en tierra
    private const float AquaticKnockbackSpeed = 6.5f; // Retroceso al recibir daño bajo el agua
    private const float SourceCenterEpsilon = 0.05f; // Umbral mínimo en X para deducir dirección de retroceso

    // Constantes de polvo de salto y aterrizaje (game feel de plataformas).
    private const float LandDustMinHeight = 1.2f; // Altura mínima de caída para levantar polvo al aterrizar
    private const float HardLandHeight = 4.5f; // Altura de caída fuerte que añade polvo extra y micro-sacudida
    private const float JumpDustRadius = 0.36f; // Radio del polvo al despegar del suelo
    private const float LandDustMinRadius = 0.38f; // Radio mínimo del polvo al aterrizar
    private const float LandDustMaxRadius = 0.72f; // Radio máximo del polvo en aterrizajes altos
    private const float HardLandShakeAmplitude = 0.06f; // Sacudida mínima al aterrizar desde gran altura
    private const float HardLandShakeDuration = 0.07f; // Duración de la sacudida por aterrizaje alto
    private static readonly Color DustColor = new Color(0.86f, 0.79f, 0.66f, 0.55f); // Tono cálido de polvo de tierra/piedra
    private static readonly Color PogoSparkColor = new Color(0.95f, 0.98f, 1f, 0.85f); // Chispa clara al conectar pogo

    // Health is measured in quarter hearts. CampaignData owns the persistent value.
    public int health = 12;
    public bool isDead;
    public bool aquatic;
    public float DoubleJumpTime { get; private set; } = -10f;
    public WeaponCombat Combat { get; private set; }
    public Vector2 Center => (Vector2)transform.position+Vector2.up*.78f;
    public bool EnSuelo => enSuelo;
    public bool IsInvulnerable => Time.time < invulnerableUntil;
    public int AttackSequence { get; private set; }
    public SlashDirection AttackDir { get; private set; } = SlashDirection.Side;
    public float Facing => facing;
    public int FocusEnergy => storedFocusEnergy;
    public bool IsFocusing => focusing;
    public float FocusProgress => focusing ? Mathf.Clamp01(focusTimer / FocusChannelDuration) : 0f;
    // Ventana del golpe medida desde el inicio del ataque (escalada por Filo veloz).
    public float SwordSpeedMultiplier => Game?.Data != null ? Game.Data.SwordSpeedMultiplier : 1f;
    public float SwordReachMultiplier => Game?.Data != null ? Game.Data.SwordReachMultiplier : 1f;
    public float CurrentAttackDuration => AttackDuration / SwordSpeedMultiplier;
    public float CurrentSwingStart => SwingStart / SwordSpeedMultiplier;
    public float CurrentSwingEnd => SwingEnd / SwordSpeedMultiplier;
    public bool SwingActive => Game!=null&&Game.CanPlay&&Time.time<attackUntil&&AttackElapsed>=CurrentSwingStart&&AttackElapsed<=CurrentSwingEnd;
    public float AttackElapsed => currentAttackDuration-(attackUntil-Time.time);
    public bool IsDashing => Time.time<dashUntil;
    public string VisualState => isDead ? "Death" : Time.time < damageUntil ? "Hurt" : Time.time < dashUntil ? "Dash" : Time.time < attackUntil ? "Melee" : Combat!=null&&Combat.Firing?"Ranged":focusing?"Idle":aquatic?(inputY>.2f?"Up":inputY<-.2f?"Down":Mathf.Abs(inputX)>.01f?"Swim":Game?.Data?.reloadRemaining>0?"Reload":"Idle"):!enSuelo ? (Time.time-DoubleJumpTime<.15f||(rb != null && rb.linearVelocity.y > .1f) ? "Jump" : "Fall") : Mathf.Abs(inputX) > .01f ? "Run" : "Idle";
    public bool InDanger => damageUntil > Time.time || attackUntil > Time.time || dashUntil > Time.time;

    private static int storedFocusEnergy;
    private static string storedFocusCampaignId;

    private bool enSuelo, wasGrounded, pogoRising, focusing;
    private Rigidbody2D rb;
    private Collider2D[] weapons;
    private Vector3[] weaponLocalPositions;
    private Quaternion[] weaponLocalRotations;
    private readonly Collider2D[] swordHits = new Collider2D[24];
    private readonly HashSet<Object> hitTargetsThisSwing = new HashSet<Object>();
    private int resolvedSwingSequence = -1;
    private bool enemyFeedbackThisSwing, reactionThisSwing;
    private float inputX, inputY, groundedUntil, jumpUntil, damageUntil, invulnerableUntil, attackUntil, dashUntil, dashReady, currentAttackDuration = AttackDuration;
    private float recoilUntil, recoilVelocityX, focusTimer, nextFocusPulse, airPeakY;
    private float facing = 1;
    private int airJumpsLeft, airDashesLeft;
    private GameRuntime Game => GameRuntime.Instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetFocusStatics() { storedFocusEnergy = 0; storedFocusCampaignId = null; }

    private void Awake()
    {
        fuerzaSalto=velocidadSalto;dobleSaltoFactor=.92f;
        rb = GetComponent<Rigidbody2D>(); if(animator==null)animator=GetComponent<Animator>();
        if(aquatic){rb.gravityScale=0;rb.linearDamping=0;}else rb.gravityScale=gravedadCaida;
        Combat=GetComponent<WeaponCombat>();
        // Desactivamos SierraSword legado para que la hitbox direccional (lateral/arriba/abajo) y el pogo no se dupliquen.
        var legacySword = GetComponent<SierraSword>(); if (legacySword != null) legacySword.enabled = false;
        var list=new List<Collider2D>();
        foreach(var c in GetComponentsInChildren<Collider2D>(true)) if(c.CompareTag("weapon"))list.Add(c);
        weapons=list.ToArray();
        weaponLocalPositions = new Vector3[weapons.Length];
        weaponLocalRotations = new Quaternion[weapons.Length];
        for (int i = 0; i < weapons.Length; i++) { weaponLocalPositions[i] = weapons[i].transform.localPosition; weaponLocalRotations[i] = weapons[i].transform.localRotation; }
        airPeakY = transform.position.y;
    }
    private void Start() { fuerzaSalto=velocidadSalto; ApplyCampaign(); }
    public void SetAquatic(bool value)
    {
        if(aquatic==value)return;
        aquatic=value;attackUntil=dashUntil=jumpUntil=groundedUntil=recoilUntil=0;enSuelo=pogoRising=false;CancelFocus();
        rb.gravityScale=value?0:gravedadCaida;rb.linearDamping=0;
        var body=GetComponent<CapsuleCollider2D>();body.direction=value?CapsuleDirection2D.Horizontal:CapsuleDirection2D.Vertical;
        body.size=value?new Vector2(2.7f,1.55f):new Vector2(1.65f,2.5f);
        if(value&&Game?.Data!=null)Game.Data.equippedWeapon="gun";
        var driver=GetComponent<PlayerArtDriver>();if(driver!=null)driver.Install(CampaignArt.Current);
    }
    public void ApplyCampaign()
    {
        if(Combat==null)Combat=GetComponent<WeaponCombat>();
        if(Game?.Data==null)return;
        if (storedFocusCampaignId != Game.Data.campaignId) { storedFocusCampaignId = Game.Data.campaignId; storedFocusEnergy = 0; }
        health=Game.Data.healthQuarters;isDead=health<=0;
        if (isDead) { storedFocusEnergy = 0; CancelFocus(); }
    }
    private void Update()
    {
        ApplyCampaign();
        var ground=Physics2D.BoxCast(transform.position+Vector3.up*.1f,new Vector2(.7f,.05f),0,Vector2.down,longitudRaycast+.05f,layerSuelo);
        enSuelo=!aquatic&&ground.collider!=null&&ground.normal.y>.5f&&rb.linearVelocity.y<=.1f;
        if(enSuelo)
        {
            if (!wasGrounded && !aquatic) HandleLandingDust();
            groundedUntil=Time.time+CoyoteDuration;airJumpsLeft=saltosAereos;airDashesLeft=dashesAereos;pogoRising=false;
            airPeakY = transform.position.y;
        }
        else if (!aquatic)
        {
            airPeakY = Mathf.Max(airPeakY, transform.position.y);
            if (rb.linearVelocity.y <= 0.1f) pogoRising = false;
        }
        wasGrounded = enSuelo;

        bool allowed=Game!=null&&Game.InputAllowed&&!isDead&&GetComponent<PlayerEmotes>()?.Active!=true;
        UpdateFocus(allowed);
        inputX=allowed&&Time.time>=damageUntil&&!focusing?(GameInput.Held("Derecha")?1:0)-(GameInput.Held("Izquierda")?1:0):0;
        inputY=allowed&&aquatic&&Time.time>=damageUntil?(GameInput.Held("Nadar arriba")?1:0)-(GameInput.Held("Nadar abajo")?1:0):0;
        if(allowed&&!focusing)
        {
            bool dashFromGround=enSuelo||groundedUntil>Time.time;
            if((enSuelo||aquatic)&&!InDanger)Game.CaptureSafePosition(transform.position);
            if(!aquatic&&GameInput.Down("Saltar"))jumpUntil=Time.time+JumpBufferDuration;
            if(jumpUntil>Time.time&&groundedUntil>Time.time&&Time.time>=damageUntil)
            {rb.linearVelocity=new Vector2(rb.linearVelocity.x,fuerzaSalto);jumpUntil=groundedUntil=0;enSuelo=false;pogoRising=false;PlasmaEffects.Burst(transform.position,DustColor,JumpDustRadius);}
            // Doble salto: un salto extra en el aire (requiere recompensa del Director o modo trucos; se recarga en suelo o pogo).
            else if(!aquatic&&GameInput.Down("Saltar")&&(Game.Data.doubleJump||(DeveloperTools.SessionActive&&DeveloperTools.AllAbilities))&&groundedUntil<=Time.time&&airJumpsLeft>0&&Time.time>=damageUntil&&Time.time>=dashUntil)
            {airJumpsLeft--;jumpUntil=0;pogoRising=false;DoubleJumpTime=Time.time;rb.linearVelocity=new Vector2(rb.linearVelocity.x,velocidadSalto*dobleSaltoFactor);PlasmaEffects.Burst(transform.position,new Color(.85f,.95f,1,.6f),.4f);CampaignAudio.Play("jump");}
            if(Game.AttackInputAllowed&&(GameInput.Down("Atacar")||GameInput.Held("Atacar"))&&Game.Data.sword&&Game.Data.equippedWeapon=="sword")Attack();
            // Dash: desde el suelo o uno en el aire (se recarga al tocar el suelo o al hacer pogo), como en Hollow Knight.
            if(!aquatic&&GameInput.Down("Dash")&&Game.Data.dash&&(dashFromGround||airDashesLeft>0)&&Time.time>=dashReady&&Combat?.Blocking!=true)
            {if(!dashFromGround)airDashesLeft--;pogoRising=false;recoilUntil=0;dashUntil=Time.time+dashDuration;dashReady=dashUntil+dashCooldown;}
        }
        bool attacking=allowed&&Time.time<attackUntil;
        UpdateWeaponColliders(attacking && AttackElapsed >= CurrentSwingStart && AttackElapsed <= CurrentSwingEnd);
        Movement();
        if(animator!=null)
        {animator.SetBool("enSuelo",enSuelo);animator.SetBool("damage",Time.time<damageUntil);animator.SetBool("Attack",attacking);animator.SetBool("Die",isDead);}
    }
    private void FixedUpdate()
    {
        if(Game==null||!Game.CanPlay||isDead)return;
        if(SwingActive) ProcessSwordSwing();
        if(Time.time<damageUntil)
        {
            if(!aquatic)
            {
                rb.gravityScale=gravedadCaida;
                if(rb.linearVelocity.y<-velocidadCaidaMax)rb.linearVelocity=new Vector2(rb.linearVelocity.x,-velocidadCaidaMax);
            }
            return;
        }
        if(focusing)
        {
            rb.gravityScale=gravedadCaida;
            rb.linearVelocity=new Vector2(0f,Mathf.Min(0f,rb.linearVelocity.y));
            return;
        }
        float movement=Combat?.Blocking==true?.6f:1;
        if(aquatic)
        {
            Vector2 current=SwampLevel.Current!=null?SwampLevel.Current.CurrentAt(transform.position):Vector2.zero;
            if(MineLevel.Current!=null)current=MineLevel.Current.CurrentAt(transform.position);
            Vector2 desired=Vector2.ClampMagnitude(new Vector2(inputX,inputY),1)*5.3f*movement+current+Vector2.down*.12f;
            rb.linearVelocity=Vector2.MoveTowards(rb.linearVelocity,desired,24*Time.fixedDeltaTime);return;
        }
        float belt=MineLevel.Current!=null&&enSuelo?MineLevel.Current.BeltAt(transform.position):0;
        bool dashing=Time.time<dashUntil;
        if(dashing)
        {
            rb.gravityScale=0;
            rb.linearVelocity=new Vector2(facing*15,0);
        }
        else
        {
            if(rb.linearVelocity.y>.1f)
                rb.gravityScale=(GameInput.Held("Saltar")||pogoRising)?gravedadSubida:gravedadCorte;
            else
                rb.gravityScale=gravedadCaida;
            float vy=Mathf.Max(rb.linearVelocity.y,-velocidadCaidaMax);
            float vx = Time.time < recoilUntil ? recoilVelocityX + inputX * velocidad * SideRecoilInputWeight : inputX * velocidad * movement + belt;
            rb.linearVelocity=new Vector2(vx,vy);
        }
    }
    public void Movement()
    {
        if(animator!=null)animator.SetFloat("Movement",inputX);
        if(inputX!=0){facing=Mathf.Sign(inputX);transform.localScale=new Vector3(facing*Mathf.Abs(transform.localScale.x),transform.localScale.y,transform.localScale.z);}
    }
    public void TakeDamage(Vector2 direction,int amount) { DamageQuarters(direction,amount*2); }
    public void DamageQuarters(Vector2 direction,int quarters,bool blockable=false)
    {
        if(Game==null||!Game.CanPlay||quarters<=0||Time.time<invulnerableUntil||Time.time<dashUntil)return;   // invulnerable durante todo el dash y los i-frames
        if(blockable&&Combat!=null&&Combat.BlockMelee(direction))return;
        if(DeveloperTools.InfiniteLife)quarters=0;   // vida infinita: conserva retroceso y parpadeo, pero no resta
        CancelFocus();
        CampaignAudio.Play(Game.Data.healthQuarters<=quarters?"death":"hurt",false,true);
        Game.Data.healthQuarters=Mathf.Max(0,Game.Data.healthQuarters-quarters);
        damageUntil=Time.time+HurtStunDuration;
        invulnerableUntil=Time.time+InvulnerabilityDuration;
        attackUntil=dashUntil=jumpUntil=recoilUntil=0;pogoRising=false;
        GameFeel.Hitstop(DamageHitstopSeconds);
        GameFeel.Shake(DamageShakeAmplitude,DamageShakeDuration);
        FlashPlayer(DamageFlashSeconds);
        rb.linearVelocity=Vector2.zero;
        if(Game.Data.healthQuarters>0)
        {
            if(aquatic)
            {
                Vector2 away=Center-direction;
                if(away.sqrMagnitude<SourceCenterEpsilon*SourceCenterEpsilon)away=new Vector2(-facing,0.2f);
                rb.linearVelocity=away.normalized*AquaticKnockbackSpeed;
            }
            else
            {
                rb.gravityScale=gravedadCaida;
                float dx=transform.position.x-direction.x;
                float pushDir=Mathf.Abs(dx)<SourceCenterEpsilon?-facing:Mathf.Sign(dx);
                rb.linearVelocity=new Vector2(pushDir*DamageKnockbackX,DamageKnockbackY);
            }
        }
        ApplyCampaign();Game.NotifyChanged();
    }
    public void StopDamage(){damageUntil=invulnerableUntil=0;}
    public void Attack()
    {
        if(!aquatic&&Game?.InputAllowed==true&&Game.Data.sword&&Game.Data.equippedWeapon=="sword"&&Time.time>=attackUntil&&Time.time>=damageUntil&&!focusing&&Combat?.Blocking!=true)
        {
            AttackDir=GameInput.UpHeld()?SlashDirection.Up:(!enSuelo&&GameInput.DownHeld()?SlashDirection.Down:SlashDirection.Side);
            currentAttackDuration=CurrentAttackDuration;
            attackUntil=Time.time+currentAttackDuration;
            AttackSequence++;
            SlashEffect.Spawn(transform,SlashOffsetFor(AttackDir),AttackDir,facing,SwordReachMultiplier);
        }
    }
    public void StopAttack(){attackUntil=0;}
    public void RespawnAt(Vector3 position)
    {
        if(Game?.Data==null||isDead)return;
        CancelFocus();
        if(!DeveloperTools.InfiniteLife)
            Game.Data.healthQuarters=Mathf.Max(0,Game.Data.healthQuarters-2);
        ApplyCampaign();
        damageUntil=Time.time+RespawnStunDuration;invulnerableUntil=Time.time+InvulnerabilityDuration;
        attackUntil=dashUntil=recoilUntil=0;pogoRising=false;rb.linearVelocity=Vector2.zero;
        if(!isDead){transform.position=position;airPeakY=position.y;}
        Game.NotifyChanged();
    }
    private void OnTriggerEnter2D(Collider2D collision)
    {if(collision.CompareTag("attackEnemy"))TakeDamage(collision.transform.position,1);}
    private void OnDrawGizmos(){Gizmos.color=Color.red;Gizmos.DrawLine(transform.position,transform.position+Vector3.down*longitudRaycast);}

    private Vector3 SlashOffsetFor(SlashDirection dir)
    {
        float reach=SwordReachMultiplier;
        if(dir==SlashDirection.Up)return new Vector3(0f,UpSlashOffsetY*reach,0f);
        if(dir==SlashDirection.Down)return new Vector3(0f,DownSlashOffsetY*reach,0f);
        return new Vector3(facing*SideSlashOffsetX*reach,SideSlashOffsetY,0f);
    }

    private void GetSwingHitbox(out Vector2 center,out Vector2 size)
    {
        Vector2 origin=transform.position;
        float reach=SwordReachMultiplier;
        if(AttackDir==SlashDirection.Up){center=origin+new Vector2(0f,UpHitOffsetY*reach);size=new Vector2(VerticalHitWidth*reach,VerticalHitHeight*reach);}
        else if(AttackDir==SlashDirection.Down){center=origin+new Vector2(0f,DownHitOffsetY*reach);size=new Vector2(VerticalHitWidth*reach,VerticalHitHeight*reach);}
        else {center=origin+new Vector2(facing*SideHitOffsetX*reach,SideHitOffsetY);size=new Vector2(SideHitWidth*reach,SideHitHeight*reach);}
    }

    private void UpdateWeaponColliders(bool active)
    {
        if(weapons==null||weapons.Length==0)return;
        GetSwingHitbox(out Vector2 hitCenter,out _);
        float zAngle=AttackDir==SlashDirection.Up?90f:AttackDir==SlashDirection.Down?-90f:0f;
        for(int i=0;i<weapons.Length;i++)
        {
            var w=weapons[i];if(w==null)continue;
            w.enabled=active;
            if(active)
            {
                if(AttackDir==SlashDirection.Side){w.transform.localPosition=weaponLocalPositions[i];w.transform.localRotation=weaponLocalRotations[i];}
                else {w.transform.position=hitCenter;w.transform.rotation=Quaternion.Euler(0f,0f,zAngle);}
            }
            else {w.transform.localPosition=weaponLocalPositions[i];w.transform.localRotation=weaponLocalRotations[i];}
        }
    }

    private void ProcessSwordSwing()
    {
        if(resolvedSwingSequence!=AttackSequence)
        {
            resolvedSwingSequence=AttackSequence;
            hitTargetsThisSwing.Clear();
            enemyFeedbackThisSwing=false;
            reactionThisSwing=false;
        }
        GetSwingHitbox(out Vector2 center,out Vector2 size);
        var filter=new ContactFilter2D{useTriggers=true};
        int count=Physics2D.OverlapBox(center,size,0f,filter,swordHits);
        bool hitEnemy=false,hitPogoNonEnemy=false;
        Vector2 sparkPoint=center;

        for(int i=0;i<count;i++)
        {
            var col=swordHits[i];
            if(col==null||col.transform.IsChildOf(transform))continue;
            var target=col.GetComponentInParent<SierraDamageTarget>();
            if(target!=null)
            {
                if(hitTargetsThisSwing.Add(target))
                {
                    target.SwordHit(AttackSequence,transform.position);
                    if(IsEnemyTarget(target))
                    {
                        hitEnemy=true;
                        sparkPoint=col.bounds.center;
                        AddFocusEnergy(FocusGainPerHit);
                    }
                }
                continue;
            }
            var legacyEnemy=col.GetComponentInParent<EnemyController>();
            if(legacyEnemy!=null&&hitTargetsThisSwing.Add(legacyEnemy))
            {
                legacyEnemy.TakeDamage(transform.position,1);
                hitEnemy=true;
                sparkPoint=col.bounds.center;
                AddFocusEnergy(FocusGainPerHit);
                continue;
            }
            if(AttackDir==SlashDirection.Down&&IsHazardCollider(col)&&hitTargetsThisSwing.Add(col))
            {
                hitPogoNonEnemy=true;
                sparkPoint=col.bounds.ClosestPoint(center);
            }
        }

        // Proyectiles destructibles y peligros sin Collider2D (CampaignProjectile, CapatazaPickaxe y MinePress).
        if(CheckProjectilesAndHazards(center,size,ref sparkPoint)) hitPogoNonEnemy=true;

        if(hitEnemy)
        {
            if(!enemyFeedbackThisSwing)
            {
                enemyFeedbackThisSwing=true;
                GameFeel.Hitstop(SwordHitstopSeconds);
                GameFeel.Shake(SwordShakeAmplitude,SwordShakeDuration);
            }
            TriggerSwingReaction(sparkPoint,true);
        }
        else if(hitPogoNonEnemy&&AttackDir==SlashDirection.Down)
        {
            TriggerSwingReaction(sparkPoint,false);
        }
    }

    private bool CheckProjectilesAndHazards(Vector2 center,Vector2 size,ref Vector2 sparkPoint)
    {
        bool pogoHit=false;
        float halfW=size.x*0.5f+ProjectileHitPadding,halfH=size.y*0.5f+ProjectileHitPadding;
        var projectiles=FindObjectsByType<CampaignProjectile>(FindObjectsSortMode.None);
        for(int i=0;i<projectiles.Length;i++)
        {
            var shot=projectiles[i];
            if(shot==null||!shot.hostile||!shot.gameObject.activeInHierarchy)continue;
            Vector2 d=(Vector2)shot.transform.position-center;
            if(Mathf.Abs(d.x)>halfW||Mathf.Abs(d.y)>halfH)continue;
            if(!hitTargetsThisSwing.Add(shot))continue;
            sparkPoint=shot.transform.position;
            if(!shot.reflectable)
            {
                PlasmaEffects.Burst(sparkPoint,PogoSparkColor,PogoSparkRadius);
                CampaignAudio.Play("impact");
                shot.Expire();
                if(AttackDir==SlashDirection.Down)pogoHit=true;
            }
            else if(AttackDir==SlashDirection.Down)
            {
                pogoHit=true;
            }
        }
        if(AttackDir!=SlashDirection.Down)return pogoHit;

        var pickaxes=FindObjectsByType<CapatazaPickaxe>(FindObjectsSortMode.None);
        for(int i=0;i<pickaxes.Length;i++)
        {
            var pick=pickaxes[i];
            if(pick==null||!pick.gameObject.activeInHierarchy)continue;
            Vector2 d=(Vector2)pick.transform.position-center;
            if(Mathf.Abs(d.x)<=halfW&&Mathf.Abs(d.y)<=halfH&&hitTargetsThisSwing.Add(pick))
            {sparkPoint=pick.transform.position;pogoHit=true;}
        }

        var presses=FindObjectsByType<MinePress>(FindObjectsSortMode.None);
        for(int i=0;i<presses.Length;i++)
        {
            var press=presses[i];
            if(press==null||press.head==null||!press.gameObject.activeInHierarchy)continue;
            Vector2 d=(Vector2)press.head.position-center;
            if(Mathf.Abs(d.x)<=size.x*0.5f+PressHeadHalfWidth&&Mathf.Abs(d.y)<=size.y*0.5f+PressHeadHalfHeight&&hitTargetsThisSwing.Add(press))
            {sparkPoint=press.head.position;pogoHit=true;}
        }
        return pogoHit;
    }

    private void TriggerSwingReaction(Vector2 sparkPoint,bool fromEnemy)
    {
        if(reactionThisSwing)return;
        if(AttackDir==SlashDirection.Down)
        {
            reactionThisSwing=true;
            rb.linearVelocity=new Vector2(rb.linearVelocity.x,velocidadSalto*PogoBounceFactor);
            airJumpsLeft=saltosAereos;
            airDashesLeft=dashesAereos;
            enSuelo=false;groundedUntil=0;pogoRising=true;
            PlasmaEffects.Burst(sparkPoint,PogoSparkColor,PogoSparkRadius);
            if(!fromEnemy)
            {
                CampaignAudio.Play("impact");
                GameFeel.Shake(PogoSparkShakeAmplitude,PogoSparkShakeDuration);
            }
        }
        else if(AttackDir==SlashDirection.Side&&fromEnemy)
        {
            reactionThisSwing=true;
            recoilVelocityX=-facing*SideRecoilSpeed;
            recoilUntil=Time.time+SideRecoilDuration;
        }
    }

    private static bool IsEnemyTarget(SierraDamageTarget target)
    {
        return !(target is SierraProp || target is SwampProp || target is MineProp);
    }

    private static bool IsHazardCollider(Collider2D col)
    {
        if(col.CompareTag("attackEnemy"))return true;
        string n=col.gameObject.name;
        return n.IndexOf("spike",System.StringComparison.OrdinalIgnoreCase)>=0||
               n.IndexOf("pincho",System.StringComparison.OrdinalIgnoreCase)>=0||
               n.IndexOf("hazard",System.StringComparison.OrdinalIgnoreCase)>=0;
    }

    private static void AddFocusEnergy(int amount)
    {
        if(amount<=0)return;
        storedFocusEnergy=Mathf.Clamp(storedFocusEnergy+amount,0,FocusMax);
    }

    private void UpdateFocus(bool allowed)
    {
        bool canFocus=allowed&&!aquatic&&enSuelo&&Game?.Data!=null&&
                      GameInput.Held("Concentrar")&&
                      storedFocusEnergy>=FocusHealCost&&
                      Game.Data.healthQuarters<Game.Data.MaximumHealth&&
                      Time.time>=damageUntil&&Time.time>=dashUntil&&Time.time>=attackUntil&&
                      Combat?.Blocking!=true;
        if(!canFocus){CancelFocus();return;}
        if(!focusing)
        {
            focusing=true;
            focusTimer=0f;
            nextFocusPulse=Time.time;
            CampaignAudio.Play("shield");
        }
        focusTimer+=Time.deltaTime;
        if(Time.time>=nextFocusPulse)
        {
            nextFocusPulse=Time.time+FocusPulseInterval;
            SlashEffect.SpawnFocusGather(transform,Vector3.up*FocusGatherOffsetY);
        }
        if(focusTimer>=FocusChannelDuration)
        {
            if(Game.Data.Heal(FocusHealQuarters))
            {
                storedFocusEnergy=Mathf.Max(0,storedFocusEnergy-FocusHealCost);
                PlasmaEffects.Burst(Center,FocusHealColor,FocusHealBurstRadius);
                CampaignAudio.Play("reload",false,true);
                FlashPlayer(FocusHealFlashSeconds);
                ApplyCampaign();
                Game.NotifyChanged();
            }
            focusTimer=0f;
            nextFocusPulse=Time.time+FocusPulseInterval;
            // Encadena automáticamente si sigue manteniendo, tiene >=33 de energía y aún le falta vida.
            if(storedFocusEnergy<FocusHealCost||Game.Data.healthQuarters>=Game.Data.MaximumHealth) CancelFocus();
        }
    }

    private void CancelFocus() { focusing=false; focusTimer=0f; }

    private void HandleLandingDust()
    {
        float dropHeight=airPeakY-transform.position.y;
        if(dropHeight<LandDustMinHeight)return;
        float t=Mathf.Clamp01((dropHeight-LandDustMinHeight)/(HardLandHeight-LandDustMinHeight));
        float radius=Mathf.Lerp(LandDustMinRadius,LandDustMaxRadius,t);
        PlasmaEffects.Burst(transform.position,DustColor,radius);
        if(dropHeight>=HardLandHeight)
            GameFeel.Shake(HardLandShakeAmplitude,HardLandShakeDuration);
    }

    private void FlashPlayer(float seconds)
    {
        var driver=GetComponent<PlayerArtDriver>();
        if(driver!=null&&driver.BodySprite!=null){GameFeel.Flash(new[]{driver.BodySprite},seconds);return;}
        var renderers=GetComponentsInChildren<SpriteRenderer>();
        if(renderers.Length>0)GameFeel.Flash(renderers,seconds);
    }
}
