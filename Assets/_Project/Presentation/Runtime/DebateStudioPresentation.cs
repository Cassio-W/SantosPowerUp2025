using System;
using System.Collections;
using Mandato.Core;
using Mandato.Run;
using UnityEngine;
using UnityEngine.AI;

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
        [SerializeField] private string idleStateName = "IdleW";
        [SerializeField] private string attackTrigger = "Attack";
        [SerializeField] private string defendTrigger = "Defend";
        [SerializeField] private string manipulateTrigger = "Manipulate";
        [SerializeField] private string hitReactionTrigger = "Hit";

        [Header("Iluminação Neutra do Estúdio")]
        [SerializeField] private Light studioKeyLight;
        [SerializeField] private Color neutralStudioColor = new Color(0.92f, 0.93f, 0.95f, 1f);
        [SerializeField] private Color playerWinAccentColor = new Color(0.84f, 0.95f, 0.88f, 1f);
        [SerializeField] private Color rivalWinAccentColor = new Color(0.96f, 0.84f, 0.84f, 1f);

        [Header("Áudio do Estúdio")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip duelWinClip;
        [SerializeField] private AudioClip duelLoseClip;
        [SerializeField] private AudioClip duelTieClip;
        [SerializeField] private AudioClip md3FinishClip;

        [Header("Ritmo de Apresentação")]
        [SerializeField] private float duelRevealDuration = 1.15f;

        private GameObject spawnedRivalInstance;
        private Vector3 originalCamLocalPos;
        private Coroutine activeSequence;

        private void Awake()
        {
            if (studioCamera == null) studioCamera = GetComponentInChildren<Camera>();
            if (studioCamera != null) originalCamLocalPos = studioCamera.transform.localPosition;
            if (studioKeyLight != null) studioKeyLight.color = neutralStudioColor;
        }

        private void OnDestroy()
        {
            if (spawnedRivalInstance != null)
            {
                Destroy(spawnedRivalInstance);
                spawnedRivalInstance = null;
            }
        }

        /// <summary>
        /// Posiciona o modelo 3D do rival (se disponível) no púlpito oposto e reinicia a iluminação neutra.
        /// </summary>
        public void SetupRival(GameObject rivalPrefab)
        {
            if (spawnedRivalInstance != null)
            {
                Destroy(spawnedRivalInstance);
                spawnedRivalInstance = null;
            }

            var prefabToSpawn = rivalPrefab != null ? rivalPrefab : defaultRivalPrefab;
            if (prefabToSpawn != null && rivalSpawnAnchor != null)
            {
                spawnedRivalInstance = Instantiate(prefabToSpawn, rivalSpawnAnchor.position, rivalSpawnAnchor.rotation, rivalSpawnAnchor);

                // Desativa navegação e controlador de gabinete para o NPC permanecer parado no púlpito do estúdio
                foreach (var agent in spawnedRivalInstance.GetComponentsInChildren<NavMeshAgent>(true))
                    agent.enabled = false;
                foreach (var npcCtrl in spawnedRivalInstance.GetComponentsInChildren<NPCController>(true))
                {
                    if (!string.IsNullOrEmpty(npcCtrl.idleAnimation))
                        idleStateName = npcCtrl.idleAnimation;
                    npcCtrl.enabled = false;
                }
                foreach (var npcPres in spawnedRivalInstance.GetComponentsInChildren<NpcPresentation>(true))
                    npcPres.enabled = false;

                if (studioCamera != null)
                {
                    Vector3 lookDir = studioCamera.transform.position - spawnedRivalInstance.transform.position;
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.001f)
                    {
                        spawnedRivalInstance.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                    }
                }

                var anim = spawnedRivalInstance.GetComponentInChildren<Animator>();
                if (anim != null)
                {
                    rivalAnimator = anim;
                    PlayIdleAnimation();
                }
            }

            if (studioKeyLight != null)
            {
                studioKeyLight.color = neutralStudioColor;
            }
        }

        private void PlayIdleAnimation()
        {
            if (rivalAnimator == null) return;

            string[] candidates = { idleStateName, "IdleW", "Idle", "idle" };
            for (int i = 0; i < candidates.Length; i++)
            {
                string state = candidates[i];
                if (string.IsNullOrEmpty(state)) continue;
                int hash = Animator.StringToHash(state);
                if (rivalAnimator.HasState(0, hash))
                {
                    rivalAnimator.Play(hash, 0, 0f);
                    return;
                }
            }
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
                    SetKeyLightColor(neutralStudioColor);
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
