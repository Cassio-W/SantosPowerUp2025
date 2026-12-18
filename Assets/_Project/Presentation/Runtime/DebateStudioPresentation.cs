using System;
using System.Collections;
using System.Collections.Generic;
using Mandato.Core;
using Mandato.Run;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Mandato.Presentation
{
    /// <summary>
    /// Apresentação 3D do Estúdio de TV (paleta neutra, câmera em primeira pessoa no púlpito)
    /// para o minigame de Debate Presidencial.
    /// Reage apenas a comandos do DebateEventController, sem conter lógica de regras.
    /// </summary>
    public class DebateStudioPresentation : MonoBehaviour
    {
        [Header("Câmera em Primeira Pessoa (Púlpito)")]
        [SerializeField] private Camera studioCamera;
        [SerializeField] private float shakeAmplitude = 0.04f;
        [SerializeField] private float shakeDuration = 0.22f;

        [Header("Rival no Púlpito Oposto")]
        [SerializeField] private Transform rivalSpawnAnchor;
        [SerializeField] private GameObject defaultRivalPrefab;
        [SerializeField] private Animator rivalAnimator;

        [Header("Jogador no Púlpito")]
        [SerializeField] private Transform playerSpawnAnchor;
        [SerializeField] private GameObject defaultPlayerPrefab;
        [SerializeField] private Animator playerAnimator;

        [Header("Animações dos Candidatos")]
        [SerializeField] private string idleStateName = "Idle01";
        [SerializeField] private string attackTrigger = "Attack";
        [SerializeField] private string defendTrigger = "Defend";
        [SerializeField] private string manipulateTrigger = "Manipulate";
        [SerializeField] private string hitReactionTrigger = "Hit";

        [Header("Iluminação Neutra do Estúdio")]
        [SerializeField] private Light studioKeyLight;
        [SerializeField] private Color neutralStudioColor = new Color(0.92f, 0.93f, 0.95f, 1f);
        [SerializeField] private Color playerWinAccentColor = new Color(0.84f, 0.95f, 0.88f, 1f);
        [SerializeField] private Color rivalWinAccentColor = new Color(0.96f, 0.84f, 0.84f, 1f);
        [SerializeField] private Color tieAccentColor = new Color(1f, 1f, 1f, 1f);

        [Header("Áudio do Estúdio")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip duelWinClip;
        [SerializeField] private AudioClip duelLoseClip;
        [SerializeField] private AudioClip duelTieClip;
        [SerializeField] private AudioClip md3FinishClip;

        [Header("Ritmo de Apresentação")]
        [SerializeField] private float duelRevealDuration = 1.15f;

        [Header("Câmera Dividida (Zoom nos Candidatos)")]
        [SerializeField] private Camera playerSplitCamera;
        [SerializeField] private Camera rivalSplitCamera;
        [SerializeField] private float splitCameraFov = 32f;
        [SerializeField] private float splitCameraDistance = 2.15f;
        [SerializeField] private float splitCameraHeight = 1.52f;
        [SerializeField] private float splitCameraLookHeight = 1.48f;

        [Header("Reações de Fim de Round (MD3)")]
        [SerializeField] private string[] positiveReactionAnimations = { "Victory", "Celebrate" };
        [SerializeField] private string[] negativeReactionAnimations = { "Defeat", "Hit" };

        private GameObject spawnedRivalInstance;
        private GameObject spawnedPlayerInstance;
        private Vector3 originalCamLocalPos;
        private Coroutine activeSequence;
        private bool ownsPlayerSplitCam;
        private bool ownsRivalSplitCam;
        private string playerPreferredIdle;
        private string rivalPreferredIdle;

        private void Awake()
        {
            if (studioCamera == null) studioCamera = GetComponentInChildren<Camera>();
            if (studioCamera != null) originalCamLocalPos = studioCamera.transform.localPosition;
            if (studioKeyLight != null) studioKeyLight.color = neutralStudioColor;
        }

        private void OnDestroy()
        {
            SetSplitScreenZoomActive(false);

            if (ownsPlayerSplitCam && playerSplitCamera != null)
            {
                Destroy(playerSplitCamera.gameObject);
                playerSplitCamera = null;
            }
            if (ownsRivalSplitCam && rivalSplitCamera != null)
            {
                Destroy(rivalSplitCamera.gameObject);
                rivalSplitCamera = null;
            }

            if (spawnedRivalInstance != null)
            {
                Destroy(spawnedRivalInstance);
                spawnedRivalInstance = null;
            }
            if (spawnedPlayerInstance != null)
            {
                Destroy(spawnedPlayerInstance);
                spawnedPlayerInstance = null;
            }
        }

        /// <summary>
        /// Alterna entre a câmera principal do estúdio e a tela dividida com zoom nos dois candidatos.
        /// </summary>
        public void SetSplitScreenZoomActive(bool active)
        {
            if (active)
            {
                if (studioCamera == null) studioCamera = GetComponentInChildren<Camera>();
                if (studioCamera == null) return;

                EnsureSplitCameras();

                if (playerSplitCamera != null)
                {
                    if (ownsPlayerSplitCam)
                    {
                        FrameCandidate(playerSplitCamera, playerSpawnAnchor);
                        playerSplitCamera.fieldOfView = splitCameraFov;
                    }
                    playerSplitCamera.rect = new Rect(0f, 0f, 0.5f, 1f);
                    playerSplitCamera.enabled = true;
                }

                if (rivalSplitCamera != null)
                {
                    if (ownsRivalSplitCam)
                    {
                        FrameCandidate(rivalSplitCamera, rivalSpawnAnchor);
                        rivalSplitCamera.fieldOfView = splitCameraFov;
                    }
                    rivalSplitCamera.rect = new Rect(0.5f, 0f, 0.5f, 1f);
                    rivalSplitCamera.enabled = true;
                }

                studioCamera.enabled = false;
            }
            else
            {
                if (playerSplitCamera != null) playerSplitCamera.enabled = false;
                if (rivalSplitCamera != null) rivalSplitCamera.enabled = false;
                if (studioCamera != null)
                {
                    studioCamera.rect = new Rect(0f, 0f, 1f, 1f);
                    studioCamera.enabled = true;
                }
            }
        }

        private void EnsureSplitCameras()
        {
            if (playerSplitCamera == null)
            {
                playerSplitCamera = CreateSplitCamera("SplitCam_Player");
                ownsPlayerSplitCam = true;
            }
            if (rivalSplitCamera == null)
            {
                rivalSplitCamera = CreateSplitCamera("SplitCam_Rival");
                ownsRivalSplitCam = true;
            }
        }

        private Camera CreateSplitCamera(string camName)
        {
            var go = new GameObject(camName);
            go.transform.SetParent(transform, worldPositionStays: false);
            var cam = go.AddComponent<Camera>();
            if (studioCamera != null)
            {
                cam.CopyFrom(studioCamera);
            }
            cam.enabled = false;
            return cam;
        }

        private void FrameCandidate(Camera cam, Transform anchor)
        {
            if (cam == null || anchor == null) return;
            Vector3 pos = anchor.position + anchor.forward * splitCameraDistance + Vector3.up * splitCameraHeight;
            Vector3 lookTarget = anchor.position + Vector3.up * splitCameraLookHeight;
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation((lookTarget - pos).normalized, Vector3.up));
        }

        /// <summary>
        /// Posiciona o modelo 3D do rival (se disponível) no púlpito oposto e reinicia a iluminação neutra.
        /// </summary>
        public void SetupRival(GameObject rivalPrefab)
        {
            SpawnSpeaker(rivalPrefab, defaultRivalPrefab, rivalSpawnAnchor, ref spawnedRivalInstance, out rivalAnimator, out rivalPreferredIdle);

            if (studioKeyLight != null)
            {
                studioKeyLight.color = neutralStudioColor;
            }
        }

        /// <summary>
        /// Posiciona o modelo 3D do jogador (ou fallback) no púlpito do jogador.
        /// </summary>
        public void SetupPlayer(GameObject playerPrefab)
        {
            SpawnSpeaker(playerPrefab, defaultPlayerPrefab, playerSpawnAnchor, ref spawnedPlayerInstance, out playerAnimator, out playerPreferredIdle);
        }

        private void SpawnSpeaker(
            GameObject requestedPrefab,
            GameObject fallbackPrefab,
            Transform anchor,
            ref GameObject spawnedInstance,
            out Animator spawnedAnimator,
            out string preferredIdle)
        {
            if (spawnedInstance != null)
            {
                Destroy(spawnedInstance);
                spawnedInstance = null;
            }
            spawnedAnimator = null;

            var prefabToSpawn = requestedPrefab != null ? requestedPrefab : fallbackPrefab;
            preferredIdle = null;
            if (prefabToSpawn == null || anchor == null) return;

            spawnedInstance = Instantiate(prefabToSpawn, anchor.position, anchor.rotation);
            spawnedInstance.transform.localScale = prefabToSpawn.transform.localScale;
            if (gameObject.scene.IsValid() && spawnedInstance.scene != gameObject.scene)
            {
                SceneManager.MoveGameObjectToScene(spawnedInstance, gameObject.scene);
            }

            // Desativa navegação e controlador de gabinete para o candidato permanecer parado no púlpito do estúdio
            foreach (var agent in spawnedInstance.GetComponentsInChildren<NavMeshAgent>(true))
                agent.enabled = false;
            foreach (var npcCtrl in spawnedInstance.GetComponentsInChildren<NPCController>(true))
            {
                if (!string.IsNullOrEmpty(npcCtrl.idleAnimation))
                    preferredIdle = npcCtrl.idleAnimation;
                npcCtrl.enabled = false;
            }
            foreach (var npcPres in spawnedInstance.GetComponentsInChildren<NpcPresentation>(true))
                npcPres.enabled = false;
            foreach (var audioSrc in spawnedInstance.GetComponentsInChildren<AudioSource>(true))
            {
                audioSrc.playOnAwake = false;
                audioSrc.Stop();
                audioSrc.enabled = false;
            }

            var anim = spawnedInstance.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                spawnedAnimator = anim;
                PlayIdleAnimation(anim, preferredIdle);
            }
        }

        private void PlayIdleAnimation(Animator targetAnimator, string preferredState)
        {
            if (targetAnimator == null) return;

            string[] candidates = { preferredState, idleStateName, "Idle01", "Idle02", "Idle03", "IdleW", "Idle", "idle" };
            for (int i = 0; i < candidates.Length; i++)
            {
                string state = candidates[i];
                if (string.IsNullOrEmpty(state)) continue;
                int hash = Animator.StringToHash(state);
                if (targetAnimator.HasState(0, hash))
                {
                    targetAnimator.Play(hash, 0, 0f);
                    return;
                }
            }
        }

        /// <summary>
        /// Dispara o impacto audiovisual do embate no momento da colisão dos símbolos na HUD.
        /// </summary>
        public void TriggerClashImpact(DebateDuelReport report)
        {
            if (report == null) return;

            TriggerRivalActionAnimation(report.rivalAction);

            if (report.duelOutcome == DebateDuelOutcome.PlayerWin)
            {
                TriggerAnimatorSafe(hitReactionTrigger);
                PlayClip(duelWinClip);
                SetKeyLightColor(playerWinAccentColor);
            }
            else if (report.duelOutcome == DebateDuelOutcome.RivalWin)
            {
                PlayClip(duelLoseClip);
                SetKeyLightColor(rivalWinAccentColor);
                if (gameObject.activeInHierarchy)
                {
                    StartCoroutine(ShakeCameraRoutine());
                }
            }
            else
            {
                PlayClip(duelTieClip);
                SetKeyLightColor(tieAccentColor);
            }

            if (report.md3JustFinished)
            {
                PlayClip(md3FinishClip);
            }
        }

        /// <summary>
        /// Toca uma reação positiva aleatória no vencedor e negativa aleatória no perdedor ao fim da MD3.
        /// </summary>
        public void PlayRoundEndReactions(bool playerWonRound)
        {
            Animator winner = playerWonRound ? playerAnimator : rivalAnimator;
            Animator loser = playerWonRound ? rivalAnimator : playerAnimator;
            PlayRandomReaction(winner, positiveReactionAnimations);
            PlayRandomReaction(loser, negativeReactionAnimations);
        }

        /// <summary>
        /// Retorna ambos os candidatos à animação de idle padrão.
        /// </summary>
        public void ReturnCandidatesToIdle()
        {
            PlayIdleAnimation(playerAnimator, playerPreferredIdle);
            PlayIdleAnimation(rivalAnimator, rivalPreferredIdle);
        }

        private static void PlayRandomReaction(Animator targetAnimator, string[] candidates)
        {
            if (targetAnimator == null || candidates == null || candidates.Length == 0) return;

            var validEntries = new List<(string name, bool isState)>();
            var animParams = targetAnimator.parameters;

            for (int i = 0; i < candidates.Length; i++)
            {
                string animName = candidates[i];
                if (string.IsNullOrWhiteSpace(animName)) continue;
                string trimmed = animName.Trim();

                if (targetAnimator.HasState(0, Animator.StringToHash(trimmed)))
                {
                    validEntries.Add((trimmed, true));
                    continue;
                }

                for (int p = 0; p < animParams.Length; p++)
                {
                    if (animParams[p].type == AnimatorControllerParameterType.Trigger &&
                        string.Equals(animParams[p].name, trimmed, StringComparison.Ordinal))
                    {
                        validEntries.Add((trimmed, false));
                        break;
                    }
                }
            }

            if (validEntries.Count == 0) return;

            var chosen = validEntries[UnityEngine.Random.Range(0, validEntries.Count)];
            if (chosen.isState)
            {
                targetAnimator.CrossFadeInFixedTime(Animator.StringToHash(chosen.name), 0.15f, 0, 0f);
            }
            else
            {
                targetAnimator.SetTrigger(chosen.name);
            }
        }

        /// <summary>
        /// Restaura a iluminação neutra do estúdio após o término do feedback do duelo.
        /// </summary>
        public void ResetStudioLighting()
        {
            SetKeyLightColor(neutralStudioColor);
        }

        /// <summary>
        /// Executa a reação audiovisual de um duelo e aciona <paramref name="onFinished"/> ao término.
        /// </summary>
        public void PlayDuelFeedback(DebateDuelReport report, Action onFinished)
        {
            if (activeSequence != null)
            {
                StopCoroutine(activeSequence);
                activeSequence = null;
            }

            if (!gameObject.activeInHierarchy)
            {
                onFinished?.Invoke();
                return;
            }

            activeSequence = StartCoroutine(PlayDuelRoutine(report, onFinished));
        }

        private IEnumerator PlayDuelRoutine(DebateDuelReport report, Action onFinished)
        {
            if (report != null)
            {
                TriggerRivalActionAnimation(report.rivalAction);

                if (report.duelOutcome == DebateDuelOutcome.PlayerWin)
                {
                    TriggerAnimatorSafe(hitReactionTrigger);
                    PlayClip(duelWinClip);
                    SetKeyLightColor(playerWinAccentColor);
                }
                else if (report.duelOutcome == DebateDuelOutcome.RivalWin)
                {
                    PlayClip(duelLoseClip);
                    SetKeyLightColor(rivalWinAccentColor);
                    yield return ShakeCameraRoutine();
                }
                else
                {
                    PlayClip(duelTieClip);
                    SetKeyLightColor(tieAccentColor);
                }

                if (report.md3JustFinished)
                {
                    PlayClip(md3FinishClip);
                }
            }

            float wait = Math.Max(0.1f, duelRevealDuration);
            yield return new WaitForSecondsRealtime(wait);

            SetKeyLightColor(neutralStudioColor);
            activeSequence = null;
            onFinished?.Invoke();
        }

        private void TriggerRivalActionAnimation(DebateAction action)
        {
            string trigger = action switch
            {
                DebateAction.Attack => attackTrigger,
                DebateAction.Defend => defendTrigger,
                DebateAction.Manipulate => manipulateTrigger,
                _ => string.Empty
            };
            TriggerAnimatorSafe(trigger);
        }

        private void TriggerAnimatorSafe(string triggerName)
        {
            if (rivalAnimator == null || string.IsNullOrEmpty(triggerName)) return;
            try
            {
                rivalAnimator.SetTrigger(triggerName);
            }
            catch
            {
                // Parâmetro opcional no Animator do modelo 3D
            }
        }

        private void PlayClip(AudioClip clip)
        {
            if (sfxSource != null && clip != null)
            {
                sfxSource.PlayOneShot(clip);
            }
        }

        private void SetKeyLightColor(Color color)
        {
            if (studioKeyLight != null)
            {
                studioKeyLight.color = color;
            }
        }

        private IEnumerator ShakeCameraRoutine()
        {
            if (studioCamera == null || shakeDuration <= 0f || shakeAmplitude <= 0f) yield break;

            float elapsed = 0f;
            while (elapsed < shakeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float damp = 1f - Mathf.Clamp01(elapsed / shakeDuration);
                Vector2 offset = UnityEngine.Random.insideUnitCircle * (shakeAmplitude * damp);
                studioCamera.transform.localPosition = originalCamLocalPos + new Vector3(offset.x, offset.y, 0f);
                yield return null;
            }

            studioCamera.transform.localPosition = originalCamLocalPos;
        }
    }
}
