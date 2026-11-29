using UnityEngine;

namespace JuanCapi
{
    /// <summary>
    /// Pelea final contra Las Capatazas (inspirada en Sisters of Battle de Hollow Knight), en la arena compacta (x 172–196).
    /// Fase 1: pelea la hermana central sola; al llegar a 0 vida no muere, hace pose de retirada y regresa a su palco.
    /// Fase 2: restaura su vida y bajan LAS TRES con ataque coordinado (nunca dos el mismo ataque a la vez, escalonado ~0.3 s).
    /// Al caer cada hermana en fase 2, las sobrevivientes se vuelven más rápidas y agresivas; la última sola es la más difícil.
    /// Final: reverencia de honor, los palcos suben, se guarda "CAPATAZAS" en CP_X04 y se abre la salida hacia el epílogo.
    /// </summary>
    public sealed class CapatazasBoss : MonoBehaviour
    {
        public const string DefeatedId = "CAPATAZAS"; // Identificador persistente de derrota de Las Capatazas
        private enum Stage { Waiting, Intro, Phase1, Transition, Phase2, Ending, Resolved }
        private enum TransitionStep { WaitingRetreat, CenterSeated, SidesStanding, AllStanding }

        // Estructura del encuentro y repertorio de ataques
        private const int SisterCount = 3;              // Cantidad fija de hermanas Capatazas (0 izquierda, 1 centro, 2 derecha)
        private const int CenterSisterIndex = 1;        // Índice de la hermana central que pelea sola en fase 1
        private const int AttackTypeCount = 3;          // Cantidad de ataques del repertorio (Lunge, Dive, Throw)
        private const int AttackPermutationCount = 6;   // Total de permutaciones distintas de los 3 ataques (3! = 6)
        private const int UninitializedFallenCount = -1; // Marca inicial para forzar la primera sincronización de agresividad en fase 2

        // Cadencias, escalonado y escalado de agresividad por hermanas caídas (estilo Sisters of Battle)
        public const float Phase1AttackPause = 0.4f;    // Pausa entre ataques en fase 1 (~0.4 s)
        public const float Phase2AttackPause = 0.35f;   // Pausa de referencia en fase 2 (conservada por compatibilidad)
        public const float Phase2AttackStagger = 0.3f;  // Escalonado base entre inicios de ataque de hermanas en una oleada (~0.3 s)
        private const float Phase2WavePause = 0.45f;    // Respiro base entre oleadas coordinadas de fase 2
        private const float Phase1SpeedMultiplier = 1f; // Velocidad base de la hermana solitaria en fase 1
        private const float Phase1PauseMultiplier = 1f; // Pausa base de la hermana solitaria en fase 1
        private const float Phase2SpeedTier0 = 1f;      // Multiplicador de velocidad con las 3 hermanas vivas en fase 2
        private const float Phase2SpeedTier1 = 1.18f;   // Multiplicador de velocidad tras caer 1 hermana (2 activas)
        private const float Phase2SpeedTier2 = 1.38f;   // Multiplicador de velocidad tras caer 2 hermanas (última sola, máxima dificultad)
        private const float Phase2PauseTier0 = 1f;      // Multiplicador de pausas/avisos con 3 hermanas vivas
        private const float Phase2PauseTier1 = 0.78f;   // Menos pausa y avisos más ceñidos al quedar 2 hermanas
        private const float Phase2PauseTier2 = 0.52f;   // Pausa mínima al quedar la última hermana para un duelo final intenso

        // Pesos de selección aleatoria ponderada (repertorio completo sin repetir dos veces seguidas)
        private const float LungeWeight = 1.15f;        // Peso de embestida por el suelo (ataque clásico rápido de salto)
        private const float DiveWeight = 1.2f;          // Peso de caída en picada diagonal desde lo alto de la pared
        private const float ThrowWeight = 0.85f;        // Peso del pico bumerán (frecuente pero sin saturar el espacio)
        private const float HalfProbability = 0.5f;     // Probabilidad equitativa 50/50 para elegir costado en picado solitario

        // Coordenadas y tiempos del encuentro en la arena compacta (contrato: muros 172–196, centro 184, palcos 176/184/192)
        private const float DefaultTriggerX = 175f;     // Coordenada X que dispara la entrada al combate dentro de la arena compacta
        private const float DefaultCenterX = 184f;      // Centro horizontal de la arena donde descienden las hermanas
        private const string VictoryCheckpointId = "CP_X04"; // Punto de control de MansionArena guardado al vencer
        private const float VictorySpawnX = 197.5f;     // Posición X segura tras la salida de la arena compacta al ganar
        private const float VictorySpawnY = 0.08f;      // Altura sobre el suelo base y=0 para el punto de guardado
        private const float IntroDuration = 1.6f;       // Duración de la presentación cuando la hermana central se levanta
        private const float Phase1StartDelay = 2.0f;    // Respiro inicial antes del primer ataque en fase 1
        private const float Phase2StartDelay = 2.0f;    // Respiro tras el descenso simultáneo de las tres en fase 2
        private const float TransitionRestDelay = 0.55f; // Instantes con la hermana central sentada e invulnerable en su palco
        private const float TransitionCenterStandDelay = 0.65f; // Pausa dramática estilo Sisters of Battle antes de levantarse la central
        private const float TransitionAllDropDelay = 0.65f; // Pausa con las tres de pie antes de descender juntas a la arena
        private const float Phase2CueShakeAmplitude = 0.09f; // Sacudida dramática al levantarse la tercera hermana para fase 2
        private const float Phase2CueShakeDuration = 0.18f; // Duración de la sacudida de anuncio de fase 2
        private const float FallenKneelRetireDelay = 0.85f; // Pausa de rodillas de una hermana caída en fase 2 antes de retirarse a su palco
        private const float EndingKneelDelay = 1.6f;    // Pausa de rodillas al caer la última hermana antes de la reverencia
        private const float EndingBowDelay = 2.2f;      // Pausa de reverencia final antes de abrir la salida
        private const float Phase2DropOffsetX = 5f;     // Separación lateral desde el centro al caer las hermanas laterales (179, 184, 189)
        private const float CageRaiseSpeed = 2.5f;      // Velocidad de ascenso de los palcos al retirarse con honor
        private const float BossLootSpawnY = 0.5f;      // Altura inicial sobre el suelo para soltar el botín al centro de la arena

        // Todas las permutaciones de los 3 ataques para asignar siempre ataques distintos sin repetir el previo de cada hermana
        private static readonly CapatazaAttack[,] AttackPermutations =
        {
            { CapatazaAttack.Lunge, CapatazaAttack.Dive, CapatazaAttack.Throw },
            { CapatazaAttack.Lunge, CapatazaAttack.Throw, CapatazaAttack.Dive },
            { CapatazaAttack.Dive, CapatazaAttack.Lunge, CapatazaAttack.Throw },
            { CapatazaAttack.Dive, CapatazaAttack.Throw, CapatazaAttack.Lunge },
            { CapatazaAttack.Throw, CapatazaAttack.Lunge, CapatazaAttack.Dive },
            { CapatazaAttack.Throw, CapatazaAttack.Dive, CapatazaAttack.Lunge }
        };

        public CapatazaSister[] sisters = new CapatazaSister[SisterCount]; // 0 izquierda, 1 centro (fase 1), 2 derecha
        public CapatazaCage[] cages = new CapatazaCage[SisterCount];
        public GameObject entrance, exit;
        public Sprite portrait;
        public float triggerX = DefaultTriggerX, centerX = DefaultCenterX;

        private Stage stage;
        private TransitionStep transitionStep;
        private float until, nextAttackAt;
        private bool endingBowed;
        private int waveCount, waveCursor, lastAppliedFallen = UninitializedFallenCount;
        private readonly int[] waveSisters = new int[SisterCount];
        private readonly CapatazaAttack[] waveAttacks = new CapatazaAttack[SisterCount];
        private readonly float[] waveSides = new float[SisterCount];
        private readonly int[] aliveBuffer = new int[SisterCount];
        private readonly float[] permWeights = new float[AttackPermutationCount];
        private readonly float[] fallenKneelUntil = new float[SisterCount];
        private readonly bool[] fallenRetired = new bool[SisterCount];

        public bool Fighting => stage >= Stage.Intro && stage <= Stage.Phase2;
        public bool Resolved => stage == Stage.Resolved;
        private GameRuntime Game => GameRuntime.Instance;
        private int MaxHealth => sisters[0].maxHealth + sisters[1].maxHealth + sisters[2].maxHealth;
        private int Remaining => sisters[0].Health + sisters[1].Health + sisters[2].Health;

        private void Start() => ResetArena();

        public void ResetArena()
        {
            triggerX = Mathf.Max(triggerX, DefaultTriggerX);
            waveCount = 0; waveCursor = 0; endingBowed = false; lastAppliedFallen = UninitializedFallenCount;
            for (int i = 0; i < SisterCount; i++) { fallenKneelUntil[i] = 0f; fallenRetired[i] = false; }
            var d = Game?.Data;
            if (d != null && (d.defeated.Contains(DefeatedId) || d.completed))
            {
                stage = Stage.Resolved;
                Gates(false);
                foreach (var cage in cages) if (cage != null) { cage.SetSeated(false); cage.Snap(cage.raisedY); }
                foreach (var s in sisters) if (s != null) s.gameObject.SetActive(false);
                return;
            }
            stage = Stage.Waiting;
            if (entrance != null) entrance.SetActive(false);
            if (exit != null) exit.SetActive(true);
            for (int i = 0; i < SisterCount; i++)
            {
                if (cages[i] != null) { cages[i].Snap(cages[i].restY); cages[i].SetSeated(true); }
                if (sisters[i] != null) sisters[i].ResetForEncounter(cages[i] != null ? cages[i].SeatPosition : sisters[i].transform.position);
            }
        }

        private void Gates(bool on) { if (entrance != null) entrance.SetActive(on); if (exit != null) exit.SetActive(on); }

        private void Update()
        {
            if (Game?.CanPlay != true) return;
            UpdateEncounterMeter();
            switch (stage)
            {
                case Stage.Waiting:
                    if (Game.Player.transform.position.x > triggerX)
                    {
                        stage = Stage.Intro; Gates(true); until = Time.time + IntroDuration;
                        cages[CenterSisterIndex].SetSeated(true, standingUp: true);
                        CampaignAudio.Play("warning", false, true);
                    }
                    break;
                case Stage.Intro:
                    if (CheckCheatAllDefeated()) break;
                    if (Time.time >= until)
                    {
                        cages[CenterSisterIndex].SetSeated(false);
                        sisters[CenterSisterIndex].PrepareForPhase1(cages[CenterSisterIndex].SeatPosition);
                        sisters[CenterSisterIndex].DropFrom(cages[CenterSisterIndex].SeatPosition, centerX);
                        stage = Stage.Phase1; nextAttackAt = Time.time + Phase1StartDelay;
                    }
                    break;
                case Stage.Phase1:
                    if (CheckCheatAllDefeated()) break;
                    if (sisters[CenterSisterIndex].RetreatingFromPhase1)
                    {
                        stage = Stage.Transition;
                        transitionStep = TransitionStep.WaitingRetreat;
                        CampaignProjectile.ClearHostile();
                    }
                    else TickPhase1();
                    break;
                case Stage.Transition:
                    if (CheckCheatAllDefeated()) break;
                    TickTransition();
                    break;
                case Stage.Phase2:
                    TickPhase2();
                    break;
                case Stage.Ending:
                    TickEnding();
                    break;
            }
        }

        private void UpdateEncounterMeter()
        {
            if (stage == Stage.Phase1) Game.UI.EncounterMeter(sisters[CenterSisterIndex].Health, sisters[CenterSisterIndex].maxHealth, true, "LAS CAPATAZAS", portrait);
            else if (stage == Stage.Transition) Game.UI.EncounterMeter(0, sisters[CenterSisterIndex].maxHealth, true, "LAS CAPATAZAS", portrait);
            else if (stage == Stage.Phase2) Game.UI.EncounterMeter(Remaining, MaxHealth, true, "LAS CAPATAZAS", portrait);
            else Game.UI.EncounterMeter(0, MaxHealth, false, "LAS CAPATAZAS", portrait);
        }

        // ---------- Fase 1: duelo individual con variedad ponderada sin repeticiones ----------

        private void TickPhase1()
        {
            var solo = sisters[CenterSisterIndex];
            if (solo.Busy) { nextAttackAt = Time.time + Phase1AttackPause; return; }
            if (solo.Defeated || solo.RetreatingFromPhase1 || Time.time < nextAttackAt) return;
            CapatazaAttack next = PickWeightedSingleAttack(solo.LastAttackIndex);
            solo.Begin(next, ChooseSoloSide(next), Phase1SpeedMultiplier, Phase1PauseMultiplier);
            nextAttackAt = Time.time + Phase1AttackPause;
        }

        // ---------- Transición estilo Sisters of Battle: retirada al palco y descenso de las tres ----------

        private void TickTransition()
        {
            switch (transitionStep)
            {
                case TransitionStep.WaitingRetreat:
                    if (sisters[CenterSisterIndex].ReadyAtCageAfterRetreat)
                    {
                        cages[CenterSisterIndex].SetSeated(true);
                        transitionStep = TransitionStep.CenterSeated;
                        until = Time.time + TransitionRestDelay;
                    }
                    break;
                case TransitionStep.CenterSeated:
                    if (Time.time >= until)
                    {
                        cages[0].SetSeated(true, standingUp: true);
                        cages[2].SetSeated(true, standingUp: true);
                        CampaignAudio.Play("warning", false, true);
                        transitionStep = TransitionStep.SidesStanding;
                        until = Time.time + TransitionCenterStandDelay;
                    }
                    break;
                case TransitionStep.SidesStanding:
                    if (Time.time >= until)
                    {
                        cages[CenterSisterIndex].SetSeated(true, standingUp: true);
                        CampaignAudio.Play("warning", false, true);
                        GameFeel.Shake(Phase2CueShakeAmplitude, Phase2CueShakeDuration);
                        transitionStep = TransitionStep.AllStanding;
                        until = Time.time + TransitionAllDropDelay;
                    }
                    break;
                case TransitionStep.AllStanding:
                    if (Time.time >= until)
                    {
                        sisters[0].PrepareForPhase2();
                        sisters[CenterSisterIndex].RestoreForPhase2();
                        sisters[2].PrepareForPhase2();
                        for (int i = 0; i < SisterCount; i++) { cages[i].SetSeated(false); fallenKneelUntil[i] = 0f; fallenRetired[i] = false; }
                        sisters[0].DropFrom(cages[0].SeatPosition, centerX - Phase2DropOffsetX);
                        sisters[CenterSisterIndex].DropFrom(cages[CenterSisterIndex].SeatPosition, centerX);
                        sisters[2].DropFrom(cages[2].SeatPosition, centerX + Phase2DropOffsetX);
                        waveCount = 0; waveCursor = 0; lastAppliedFallen = UninitializedFallenCount;
                        stage = Stage.Phase2;
                        nextAttackAt = Time.time + Phase2StartDelay;
                    }
                    break;
            }
        }

        // ---------- Fase 2: Director coordinado de 3 hermanas con escalonado y escalado al caer ----------

        private void TickPhase2()
        {
            int aliveCount = 0;
            for (int i = 0; i < SisterCount; i++)
            {
                if (!sisters[i].Defeated) { aliveBuffer[aliveCount++] = i; continue; }
                UpdateFallenSister(i);
            }
            if (aliveCount == 0) { EnterEnding(); return; }

            int fallenCount = SisterCount - aliveCount;
            GetPhase2Multipliers(fallenCount, out float speedMult, out float pauseMult);
            if (fallenCount != lastAppliedFallen)
            {
                bool escalated = lastAppliedFallen != UninitializedFallenCount && fallenCount > lastAppliedFallen;
                lastAppliedFallen = fallenCount;
                for (int i = 0; i < aliveCount; i++) sisters[aliveBuffer[i]].SetAggression(speedMult, pauseMult);
                if (escalated) CampaignAudio.Play("warning", false, true);
            }

            if (waveCursor < waveCount) { DispatchWaveSlot(speedMult, pauseMult); return; }
            if (AnyAliveSisterBusy(aliveCount)) { nextAttackAt = Time.time + Phase2WavePause * pauseMult; return; }
            if (Time.time < nextAttackAt) return;

            BuildCoordinatedWave(aliveCount);
            DispatchWaveSlot(speedMult, pauseMult);
        }

        private void UpdateFallenSister(int index)
        {
            if (fallenRetired[index]) return;
            var sister = sisters[index];
            if (sister.Current == CapatazaSister.State.Kneel)
            {
                if (fallenKneelUntil[index] <= 0f) fallenKneelUntil[index] = Time.time + FallenKneelRetireDelay;
                else if (Time.time >= fallenKneelUntil[index]) sister.LeaveNow();
            }
            else if (!sister.gameObject.activeSelf)
            {
                fallenRetired[index] = true;
                if (cages[index] != null) cages[index].SetSeated(true);
            }
        }

        private void DispatchWaveSlot(float speedMult, float pauseMult)
        {
            while (waveCursor < waveCount && sisters[waveSisters[waveCursor]].Defeated) waveCursor++;
            if (waveCursor >= waveCount) return;
            if (Time.time < nextAttackAt) return;
            int sisterIndex = waveSisters[waveCursor];
            CapatazaAttack nextAttack = waveAttacks[waveCursor];
            if (sisters[sisterIndex].Busy || IsAttackOccupied(nextAttack, sisterIndex)) return;
            sisters[sisterIndex].Begin(nextAttack, waveSides[waveCursor], speedMult, pauseMult);
            waveCursor++;
            nextAttackAt = Time.time + (waveCursor < waveCount ? Phase2AttackStagger * pauseMult : Phase2WavePause * pauseMult);
        }

        private void BuildCoordinatedWave(int aliveCount)
        {
            // Mezcla el orden de lanzamiento de las hermanas vivas para variar el ritmo de cada oleada
            for (int i = aliveCount - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                int tmp = aliveBuffer[i]; aliveBuffer[i] = aliveBuffer[j]; aliveBuffer[j] = tmp;
            }
            if (aliveCount == 1)
            {
                int idx = aliveBuffer[0];
                CapatazaAttack soloAttack = PickWeightedSingleAttack(sisters[idx].LastAttackIndex);
                waveSisters[0] = idx; waveAttacks[0] = soloAttack; waveSides[0] = ChooseSoloSide(soloAttack);
                waveCount = 1; waveCursor = 0;
                return;
            }

            int permCount = AttackPermutations.GetLength(0);
            float totalWeight = 0f;
            for (int p = 0; p < permCount; p++)
            {
                bool valid = true;
                float weight = 1f;
                for (int slot = 0; slot < aliveCount; slot++)
                {
                    CapatazaAttack candidate = AttackPermutations[p, slot];
                    if ((int)candidate == sisters[aliveBuffer[slot]].LastAttackIndex) { valid = false; break; }
                    weight *= AttackWeight(candidate);
                }
                permWeights[p] = valid ? weight : 0f;
                totalWeight += permWeights[p];
            }
            if (totalWeight <= 0f)
            {
                for (int p = 0; p < permCount; p++)
                {
                    float weight = 1f;
                    for (int slot = 0; slot < aliveCount; slot++) weight *= AttackWeight(AttackPermutations[p, slot]);
                    permWeights[p] = weight; totalWeight += weight;
                }
            }

            int chosen = PickWeightedIndex(permWeights, permCount, totalWeight);
            bool hasLunge = false;
            for (int slot = 0; slot < aliveCount; slot++) if (AttackPermutations[chosen, slot] == CapatazaAttack.Lunge) hasLunge = true;
            float farSide = Game.Player.transform.position.x > centerX ? -1f : 1f;
            for (int slot = 0; slot < aliveCount; slot++)
            {
                CapatazaAttack atk = AttackPermutations[chosen, slot];
                waveSisters[slot] = aliveBuffer[slot];
                waveAttacks[slot] = atk;
                // Separa Lunge y Throw en paredes opuestas para garantizar siempre un hueco esquivable y buena lectura visual
                waveSides[slot] = atk == CapatazaAttack.Lunge ? farSide
                    : atk == CapatazaAttack.Throw ? (hasLunge ? -farSide : farSide)
                    : (hasLunge ? -farSide : (Random.value < HalfProbability ? -1f : 1f));
            }
            waveCount = aliveCount;
            waveCursor = 0;
        }

        private bool AnyAliveSisterBusy(int aliveCount)
        {
            for (int i = 0; i < aliveCount; i++) if (sisters[aliveBuffer[i]].Busy) return true;
            return false;
        }

        private bool IsAttackOccupied(CapatazaAttack attack, int ignoreIndex)
        {
            for (int i = 0; i < SisterCount; i++)
                if (i != ignoreIndex && sisters[i] != null && !sisters[i].Defeated && sisters[i].OccupyingAttack && sisters[i].CurrentAttack == attack) return true;
            return false;
        }

        private static void GetPhase2Multipliers(int fallenCount, out float speedMult, out float pauseMult)
        {
            if (fallenCount <= 0) { speedMult = Phase2SpeedTier0; pauseMult = Phase2PauseTier0; return; }
            if (fallenCount == 1) { speedMult = Phase2SpeedTier1; pauseMult = Phase2PauseTier1; return; }
            speedMult = Phase2SpeedTier2; pauseMult = Phase2PauseTier2;
        }

        private static float AttackWeight(CapatazaAttack attack) =>
            attack == CapatazaAttack.Lunge ? LungeWeight : attack == CapatazaAttack.Dive ? DiveWeight : ThrowWeight;

        private CapatazaAttack PickWeightedSingleAttack(int forbiddenIndex)
        {
            float total = 0f;
            for (int i = 0; i < AttackTypeCount; i++)
            {
                permWeights[i] = i == forbiddenIndex ? 0f : AttackWeight((CapatazaAttack)i);
                total += permWeights[i];
            }
            return (CapatazaAttack)PickWeightedIndex(permWeights, AttackTypeCount, total);
        }

        private static int PickWeightedIndex(float[] weights, int count, float totalWeight)
        {
            float roll = Random.Range(0f, totalWeight);
            float acc = 0f;
            for (int i = 0; i < count; i++)
            {
                acc += weights[i];
                if (weights[i] > 0f && roll <= acc) return i;
            }
            for (int i = count - 1; i >= 0; i--) if (weights[i] > 0f) return i;
            return 0;
        }

        private float ChooseSoloSide(CapatazaAttack attack)
        {
            if (attack == CapatazaAttack.Dive) return Random.value < HalfProbability ? -1f : 1f;
            return Game.Player.transform.position.x > centerX ? -1f : 1f;
        }

        // ---------- Cierre, truco KillBosses y guardado ----------

        private bool CheckCheatAllDefeated()
        {
            if (!sisters[0].Defeated || !sisters[2].Defeated) return false;
            if (!sisters[CenterSisterIndex].Defeated) sisters[CenterSisterIndex].ForceDefeat();
            EnterEnding();
            return true;
        }

        private void EnterEnding()
        {
            stage = Stage.Ending;
            endingBowed = false;
            until = Time.time + EndingKneelDelay;
            CampaignProjectile.ClearHostile();
            for (int i = 0; i < SisterCount; i++)
                if (sisters[i].gameObject.activeSelf && sisters[i].Current == CapatazaSister.State.Kneel && cages[i] != null) cages[i].SetSeated(false);
        }

        private void TickEnding()
        {
            if (!endingBowed && Time.time >= until)
            {
                endingBowed = true;
                for (int i = 0; i < SisterCount; i++)
                {
                    if (sisters[i].gameObject.activeSelf && sisters[i].Current == CapatazaSister.State.Kneel) sisters[i].Bow();
                    else if (cages[i] != null) cages[i].SetSeated(true, standingUp: true);
                }
                until = Time.time + EndingBowDelay;
            }
            else if (endingBowed && Time.time >= until && AllSistersInactive()) Resolve();
        }

        private bool AllSistersInactive()
        {
            for (int i = 0; i < SisterCount; i++) if (sisters[i] != null && sisters[i].gameObject.activeSelf) return false;
            return true;
        }

        private void Resolve()
        {
            if (!Game.Transaction(d =>
                {
                    if (d.defeated.Contains(DefeatedId)) return false;
                    d.scene = MansionLevel.ArenaSceneId; d.region = MansionLevel.ArenaRegionName;
                    d.defeated.Add(DefeatedId); d.checkpoint = VictoryCheckpointId; d.x = VictorySpawnX; d.y = VictorySpawnY; d.z = 0f; d.hasPosition = true;
                    return true;
                }, "Las Capatazas se retiran con honor")) return;
            stage = Stage.Resolved;
            Gates(false);
            foreach (var cage in cages) if (cage != null) { cage.SetSeated(false); cage.MoveTo(cage.raisedY, CageRaiseSpeed); }
            Game.UI.EncounterMeter(0, MaxHealth, false, "", portrait);
            EnemyLoot.DropBoss(new Vector3(centerX, BossLootSpawnY, 0f), DefeatedId);
        }
    }
}
