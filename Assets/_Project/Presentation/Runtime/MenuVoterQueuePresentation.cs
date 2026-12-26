using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Mandato.Presentation
{
    /// <summary>
    /// Controla a fila visual em polilinha (ex: em L saindo da porta) de NPCs eleitores no MenuV2.
    /// Ao clicar em Jogar, a fila avança pelos vértices do L, o primeiro NPC caminha pelos waypoints
    /// até a urna e a câmera o acompanha suavemente antes de focar no anchor de seleção de personagem.
    /// </summary>
    public class MenuVoterQueuePresentation : MonoBehaviour
    {
        private sealed class VoterEntry
        {
            public GameObject Instance;
            public Transform Transform;
            public Animator Animator;
            public Renderer[] Renderers;
            public string WalkState;
            public string IdleState;
            public int WalkHash;
            public int IdleHash;
            public bool IsLeader;
            public readonly List<Vector3> Path = new List<Vector3>();
            public int PathIndex;
            public Vector3 FinalLookTarget;
            public float MoveSpeed;
            public float StartDelay;
            public bool StartedMoving;
            public bool ReachedTarget;
            public float IdlePhase;
        }

        [Header("NPCs da Fila")]
        [SerializeField] private List<GameObject> npcPrefabs = new List<GameObject>();
        [SerializeField] private int queueCount = 12;

        [Header("Layout da Fila em L e Urna")]
        [Tooltip("Polilinha da fila: índice 0 = frente da fila, intermediários = esquinas do L, último = porta.")]
        [SerializeField] private List<Vector3> queuePathPoints = new List<Vector3>
        {
            new Vector3(-4.56f, 0f, -3.8f),
            new Vector3(-4.56f, 0f, 3.2f),
            new Vector3(5.5f, 0f, 3.2f)
        };
        [SerializeField] private float slotSpacing = 1.4f;
        [SerializeField] private float lateralJitter = 0.10f;
        [Tooltip("Waypoints intermediários entre a frente da fila (slot 0) e a parada na urna.")]
        [SerializeField] private List<Vector3> walkToUrnWaypoints = new List<Vector3>
        {
            new Vector3(-2.2f, 0f, -6.4f)
        };
        [SerializeField] private Vector3 urnStopPosition = new Vector3(3.55f, 0f, -6.56f);
        [SerializeField] private Vector3 urnLookTarget = new Vector3(4.767f, 1.35f, -6.52f);

        [Header("Movimento da Fila")]
        [SerializeField] private float walkSpeed = 3.2f;
        [SerializeField] private float leaderWalkSpeed = 4.5f;
        [SerializeField] private float leaderWalkAnimSpeed = 1.35f;
        [SerializeField] private float turnSpeed = 8f;
        [SerializeField] private float followerCascadeDelay = 0.10f;
        [SerializeField] private float arrivalThreshold = 0.08f;

        [Header("Câmera Seguindo a Fila")]
        [Tooltip("Offset ao longo da direção câmera→urna em que a câmera começa a seguir a posição do líder (0 = exatamente ao passar pela câmera).")]
        [SerializeField] private float followStartPassOffset = 0f;
        [SerializeField] private float cameraFollowBackDistance = 2.4f;
        [SerializeField] private float cameraFollowHeight = 1.95f;
        [SerializeField] private float cameraFollowSideOffset = 0.75f;
        [SerializeField] private Vector3 cameraLookAtOffset = new Vector3(0f, 1.25f, 0f);
        [SerializeField] private float cameraFollowSmooth = 4.0f;
        [SerializeField] private float urnFocusDuration = 0.85f;
        [SerializeField] private bool hideLeaderAtUrn = false;

        private readonly List<VoterEntry> _voters = new List<VoterEntry>();
        private Transform _container;
        private Coroutine _sequenceCoroutine;

        public bool HasVoters => _voters.Count > 0;

        private void Start()
        {
            SpawnQueue();
        }

        private void OnDisable()
        {
            StopSequence();
        }

        public void SpawnQueue()
        {
            ClearQueue();

            if (npcPrefabs == null || npcPrefabs.Count == 0 || queueCount <= 0)
            {
                return;
            }

            if (_container == null)
            {
                var containerGo = new GameObject("VoterQueueContainer");
                _container = containerGo.transform;
                _container.SetParent(transform, false);
            }

            for (int i = 0; i < queueCount; i++)
            {
                GameObject prefab = npcPrefabs[i % npcPrefabs.Count];
                if (prefab == null) continue;

                SampleQueueSlot(i, out Vector3 slotPos, out Vector3 lookTarget);
                Quaternion facingRot = GetLookRotationHorizontal(slotPos, lookTarget);
                GameObject instance = Instantiate(prefab, slotPos, facingRot, _container);
                instance.name = $"Voter_{i:00}_{prefab.name}";

                string walkState = "Walk01";
                string idleState = "Idle01";

                var npcController = instance.GetComponent<NPCController>() ?? instance.GetComponentInChildren<NPCController>();
                if (npcController != null)
                {
                    if (!string.IsNullOrEmpty(npcController.walkAnimation)) walkState = npcController.walkAnimation;
                    if (!string.IsNullOrEmpty(npcController.idleAnimation)) idleState = npcController.idleAnimation;
                    npcController.enabled = false;
                }

                var npcPresentation = instance.GetComponent<NpcPresentation>() ?? instance.GetComponentInChildren<NpcPresentation>();
                if (npcPresentation != null)
                {
                    if (npcController == null)
                    {
                        if (!string.IsNullOrEmpty(npcPresentation.walkAnimation)) walkState = npcPresentation.walkAnimation;
                        if (!string.IsNullOrEmpty(npcPresentation.idleAnimation)) idleState = npcPresentation.idleAnimation;
                    }
                    npcPresentation.enabled = false;
                }

                var navAgents = instance.GetComponentsInChildren<NavMeshAgent>(true);
                for (int j = 0; j < navAgents.Length; j++)
                {
                    if (navAgents[j] != null) navAgents[j].enabled = false;
                }

                var colliders = instance.GetComponentsInChildren<Collider>(true);
                for (int j = 0; j < colliders.Length; j++)
                {
                    if (colliders[j] != null) colliders[j].enabled = false;
                }

                var audioSources = instance.GetComponentsInChildren<AudioSource>(true);
                for (int j = 0; j < audioSources.Length; j++)
                {
                    if (audioSources[j] != null)
                    {
                        audioSources[j].playOnAwake = false;
                        audioSources[j].Stop();
                    }
                }

                var animator = instance.GetComponent<Animator>() ?? instance.GetComponentInChildren<Animator>();
                if (animator != null)
                {
                    walkState = ResolveStateName(animator, walkState, "Walk01", "WalkW", "Walk");
                    idleState = ResolveStateName(animator, idleState, "Idle01", "IdleW", "Idle");
                }

                float idlePhase = (i * 0.27f) % 1f;
                var entry = new VoterEntry
                {
                    Instance = instance,
                    Transform = instance.transform,
                    Animator = animator,
                    Renderers = instance.GetComponentsInChildren<Renderer>(true),
                    WalkState = walkState,
                    IdleState = idleState,
                    WalkHash = Animator.StringToHash(walkState),
                    IdleHash = Animator.StringToHash(idleState),
                    IsLeader = i == 0,
                    FinalLookTarget = lookTarget,
                    MoveSpeed = i == 0 ? leaderWalkSpeed : walkSpeed,
                    StartDelay = i * followerCascadeDelay,
                    StartedMoving = false,
                    ReachedTarget = true,
                    IdlePhase = idlePhase
                };

                _voters.Add(entry);
                PlayIdleImmediate(entry);
            }
        }

        public void ClearQueue()
        {
            StopSequence();

            for (int i = 0; i < _voters.Count; i++)
            {
                if (_voters[i]?.Instance != null)
                {
                    Destroy(_voters[i].Instance);
                }
            }

            _voters.Clear();
        }

        public void PlayQueueAdvanceSequence(
            Camera cam,
            Transform urnCameraAnchor,
            float targetFov,
            float focusDuration,
            AnimationCurve focusCurve,
            Action onComplete)
        {
            StopSequence();

            if (_voters.Count == 0 || cam == null || urnCameraAnchor == null)
            {
                onComplete?.Invoke();
                return;
            }

            _sequenceCoroutine = StartCoroutine(
                QueueAdvanceAndFocusRoutine(cam, urnCameraAnchor, targetFov, focusDuration, focusCurve, onComplete));
        }

        public void ResetQueueImmediate()
        {
            StopSequence();

            for (int i = 0; i < _voters.Count; i++)
            {
                var entry = _voters[i];
                if (entry == null || entry.Transform == null) continue;

                SampleQueueSlot(i, out Vector3 slotPos, out Vector3 lookTarget);
                entry.Transform.position = slotPos;
                entry.Transform.rotation = GetLookRotationHorizontal(slotPos, lookTarget);
                entry.Path.Clear();
                entry.PathIndex = 0;
                entry.FinalLookTarget = lookTarget;
                entry.StartedMoving = false;
                entry.ReachedTarget = true;
                if (entry.Animator != null) entry.Animator.speed = 1f;
                SetRenderersVisible(entry, true);
                PlayIdleImmediate(entry);
            }
        }

        private void StopSequence()
        {
            if (_sequenceCoroutine != null)
            {
                StopCoroutine(_sequenceCoroutine);
                _sequenceCoroutine = null;
            }
        }

        private IEnumerator QueueAdvanceAndFocusRoutine(
            Camera cam,
            Transform urnCameraAnchor,
            float targetFov,
            float focusDuration,
            AnimationCurve focusCurve,
            Action onComplete)
        {
            float baseWalkSpeed = Mathf.Max(0.1f, walkSpeed);
            float baseLeaderSpeed = Mathf.Max(0.1f, leaderWalkSpeed);
            float spacing = Mathf.Max(0.01f, slotSpacing);

            for (int i = 0; i < _voters.Count; i++)
            {
                var entry = _voters[i];
                if (entry == null || entry.Transform == null) continue;

                SetRenderersVisible(entry, true);
                entry.Path.Clear();
                entry.PathIndex = 0;

                if (i == 0)
                {
                    if (walkToUrnWaypoints != null)
                    {
                        for (int w = 0; w < walkToUrnWaypoints.Count; w++)
                        {
                            entry.Path.Add(walkToUrnWaypoints[w]);
                        }
                    }
                    entry.Path.Add(urnStopPosition);
                    entry.FinalLookTarget = urnLookTarget;
                    entry.MoveSpeed = baseLeaderSpeed;
                }
                else
                {
                    float startDist = i * spacing;
                    float targetDist = (i - 1) * spacing;
                    AddIntermediateQueueCorners(entry.Path, startDist, targetDist);
                    SampleQueueSlot(i - 1, out Vector3 targetSlotPos, out Vector3 targetLookTarget);
                    entry.Path.Add(targetSlotPos);
                    entry.FinalLookTarget = targetLookTarget;
                    entry.MoveSpeed = baseWalkSpeed;
                }

                entry.StartDelay = i * Mathf.Max(0f, followerCascadeDelay);
                entry.StartedMoving = false;
                entry.ReachedTarget = entry.Path.Count == 0;
            }

            var leader = _voters[0];
            float leaderTotalDist = Mathf.Max(0.01f, CalculateRemainingPathDistance(leader));
            Vector3 smoothedMoveDir = GetInitialMoveDirection(leader);
            if (smoothedMoveDir.sqrMagnitude < 0.0001f) smoothedMoveDir = Vector3.forward;

            float elapsed = 0f;
            float threshold = Mathf.Max(0.01f, arrivalThreshold);
            Transform camTransform = cam.transform;
            Vector3 camStartPos = camTransform.position;
            Vector3 camToUrnDir = GetHorizontalDirection(camStartPos, urnStopPosition, Vector3.right);
            bool hasLeaderPassedCamera = false;

            // Fase 1: a fila anda em L; a câmera só passa a seguir a posição do líder depois que ele passar por ela
            while (!leader.ReachedTarget)
            {
                float dt = Time.deltaTime;
                elapsed += dt;

                UpdateVoters(elapsed, dt, threshold);

                if (leader.Transform != null)
                {
                    Vector3 leaderPos = leader.Transform.position;
                    float remainingDist = CalculateRemainingPathDistance(leader);
                    float progress = 1f - Mathf.Clamp01(remainingDist / leaderTotalDist);
                    float blend = 1f - Mathf.Exp(-Mathf.Max(0.1f, cameraFollowSmooth) * dt);

                    if (!hasLeaderPassedCamera)
                    {
                        Vector3 camToLeader = leaderPos - camStartPos;
                        camToLeader.y = 0f;
                        if (Vector3.Dot(camToLeader, camToUrnDir) >= followStartPassOffset)
                        {
                            hasLeaderPassedCamera = true;
                        }
                    }

                    if (!hasLeaderPassedCamera)
                    {
                        Vector3 panTarget = leaderPos + cameraLookAtOffset;
                        Vector3 panDir = panTarget - camTransform.position;
                        if (panDir.sqrMagnitude > 0.0001f)
                        {
                            Quaternion panRot = Quaternion.LookRotation(panDir.normalized, Vector3.up);
                            camTransform.rotation = Quaternion.Slerp(camTransform.rotation, panRot, blend);
                        }
                    }
                    else
                    {
                        Vector3 targetMoveDir = GetCurrentMoveDirection(leader);
                        if (targetMoveDir.sqrMagnitude > 0.0001f)
                        {
                            smoothedMoveDir = Vector3.Slerp(smoothedMoveDir, targetMoveDir.normalized, blend).normalized;
                        }

                        Vector3 sideDir = Vector3.Cross(Vector3.up, smoothedMoveDir).normalized;
                        Vector3 desiredPos = leaderPos
                            - smoothedMoveDir * cameraFollowBackDistance
                            + Vector3.up * cameraFollowHeight
                            + sideDir * cameraFollowSideOffset;

                        camTransform.position = Vector3.Lerp(camTransform.position, desiredPos, blend);

                        Vector3 lookTarget = Vector3.Lerp(
                            leaderPos + cameraLookAtOffset + smoothedMoveDir * 0.8f,
                            urnLookTarget,
                            Mathf.SmoothStep(0f, 1f, progress * 0.85f));
                        Vector3 lookDir = lookTarget - camTransform.position;
                        if (lookDir.sqrMagnitude > 0.0001f)
                        {
                            Quaternion desiredRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                            camTransform.rotation = Quaternion.Slerp(camTransform.rotation, desiredRot, blend);
                        }
                    }
                }

                yield return null;
            }

            if (hideLeaderAtUrn)
            {
                SetRenderersVisible(leader, false);
            }

            // Fase 2: foco suave da câmera no anchor da urna
            Vector3 focusStartPos = camTransform.position;
            Quaternion focusStartRot = camTransform.rotation;
            float focusStartFov = cam.fieldOfView;
            float resolvedFocusDuration = Mathf.Max(0.1f, urnFocusDuration > 0f ? urnFocusDuration : focusDuration);
            float focusElapsed = 0f;

            while (focusElapsed < resolvedFocusDuration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                focusElapsed += dt;

                UpdateVoters(elapsed, dt, threshold);

                float t = Mathf.Clamp01(focusElapsed / resolvedFocusDuration);
                float curveT = focusCurve != null ? focusCurve.Evaluate(t) : Mathf.SmoothStep(0f, 1f, t);

                camTransform.position = Vector3.Lerp(focusStartPos, urnCameraAnchor.position, curveT);
                camTransform.rotation = Quaternion.Slerp(focusStartRot, urnCameraAnchor.rotation, curveT);
                cam.fieldOfView = Mathf.Lerp(focusStartFov, targetFov, curveT);

                yield return null;
            }

            camTransform.position = urnCameraAnchor.position;
            camTransform.rotation = urnCameraAnchor.rotation;
            cam.fieldOfView = targetFov;

            // Garante que todos os seguidores concluam seus passos e entrem em idle
            for (int i = 0; i < _voters.Count; i++)
            {
                var entry = _voters[i];
                if (entry == null || entry.Transform == null) continue;

                if (!entry.ReachedTarget && entry.Path.Count > 0)
                {
                    Vector3 finalPos = entry.Path[entry.Path.Count - 1];
                    entry.Transform.position = finalPos;
                    entry.Transform.rotation = GetLookRotationHorizontal(finalPos, entry.FinalLookTarget);
                    entry.PathIndex = entry.Path.Count;
                    entry.ReachedTarget = true;
                    if (entry.Animator != null) entry.Animator.speed = 1f;
                    PlayIdleCrossFade(entry);
                }
            }

            _sequenceCoroutine = null;
            onComplete?.Invoke();
        }

        private void UpdateVoters(float elapsed, float dt, float threshold)
        {
            for (int i = 0; i < _voters.Count; i++)
            {
                var entry = _voters[i];
                if (entry == null || entry.Transform == null || entry.ReachedTarget) continue;

                if (elapsed < entry.StartDelay) continue;

                if (!entry.StartedMoving)
                {
                    entry.StartedMoving = true;
                    if (entry.Animator != null)
                    {
                        entry.Animator.speed = entry.IsLeader ? Mathf.Max(0.1f, leaderWalkAnimSpeed) : 1f;
                    }
                    PlayWalkCrossFade(entry);
                }

                float remainingStep = Mathf.Max(0.1f, entry.MoveSpeed) * dt;
                while (remainingStep > 0f && entry.PathIndex < entry.Path.Count)
                {
                    Vector3 currentPos = entry.Transform.position;
                    Vector3 waypoint = entry.Path[entry.PathIndex];
                    float dist = Vector3.Distance(currentPos, waypoint);

                    if (dist <= threshold)
                    {
                        entry.Transform.position = waypoint;
                        entry.PathIndex++;
                        continue;
                    }

                    Vector3 nextPos = Vector3.MoveTowards(currentPos, waypoint, remainingStep);
                    float moved = Vector3.Distance(currentPos, nextPos);
                    entry.Transform.position = nextPos;
                    remainingStep -= moved;

                    Vector3 moveDir = waypoint - currentPos;
                    moveDir.y = 0f;
                    if (moveDir.sqrMagnitude > 0.0001f)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(moveDir.normalized, Vector3.up);
                        entry.Transform.rotation = Quaternion.Slerp(entry.Transform.rotation, targetRot, Mathf.Clamp01(turnSpeed * dt));
                    }

                    if (Vector3.Distance(nextPos, waypoint) <= threshold)
                    {
                        entry.Transform.position = waypoint;
                        entry.PathIndex++;
                    }
                    else
                    {
                        break;
                    }
                }

                if (entry.PathIndex >= entry.Path.Count)
                {
                    entry.Transform.rotation = GetLookRotationHorizontal(entry.Transform.position, entry.FinalLookTarget);
                    entry.ReachedTarget = true;
                    if (entry.Animator != null) entry.Animator.speed = 1f;
                    PlayIdleCrossFade(entry);
                }
            }
        }

        private void SampleQueueSlot(int index, out Vector3 position, out Vector3 lookTarget)
        {
            float spacing = Mathf.Max(0.01f, slotSpacing);
            float distance = index * spacing;
            SampleQueuePath(distance, out Vector3 basePos, out Vector3 forwardToFront);

            Vector3 right = Vector3.Cross(Vector3.up, forwardToFront).normalized;
            float jitter = (index % 2 == 0 ? 1f : -1f) * lateralJitter;
            position = basePos + right * jitter;

            if (index == 0)
            {
                lookTarget = walkToUrnWaypoints != null && walkToUrnWaypoints.Count > 0
                    ? walkToUrnWaypoints[0]
                    : urnStopPosition;
            }
            else
            {
                lookTarget = position + forwardToFront * spacing;
            }
        }

        private void SampleQueuePath(float distance, out Vector3 position, out Vector3 forwardToFront)
        {
            if (queuePathPoints == null || queuePathPoints.Count == 0)
            {
                position = transform.position;
                forwardToFront = Vector3.forward;
                return;
            }

            if (queuePathPoints.Count == 1)
            {
                position = queuePathPoints[0];
                forwardToFront = GetHorizontalDirection(position, urnStopPosition, Vector3.forward);
                return;
            }

            float remaining = Mathf.Max(0f, distance);
            for (int i = 0; i < queuePathPoints.Count - 1; i++)
            {
                Vector3 a = queuePathPoints[i];
                Vector3 b = queuePathPoints[i + 1];
                Vector3 seg = b - a;
                float segLen = seg.magnitude;
                if (segLen < 0.0001f) continue;

                if (remaining <= segLen)
                {
                    float t = remaining / segLen;
                    position = Vector3.Lerp(a, b, t);
                    forwardToFront = GetHorizontalDirection(b, a, Vector3.forward);
                    return;
                }

                remaining -= segLen;
            }

            Vector3 lastA = queuePathPoints[queuePathPoints.Count - 2];
            Vector3 lastB = queuePathPoints[queuePathPoints.Count - 1];
            Vector3 lastDir = (lastB - lastA).normalized;
            if (lastDir.sqrMagnitude < 0.0001f) lastDir = Vector3.forward;
            position = lastB + lastDir * remaining;
            forwardToFront = GetHorizontalDirection(lastB, lastA, Vector3.forward);
        }

        private void AddIntermediateQueueCorners(List<Vector3> targetPath, float startDist, float targetDist)
        {
            if (queuePathPoints == null || queuePathPoints.Count < 3) return;

            float low = Mathf.Min(startDist, targetDist);
            float high = Mathf.Max(startDist, targetDist);

            var corners = new List<(float dist, Vector3 point)>();
            float accum = 0f;
            for (int i = 0; i < queuePathPoints.Count - 1; i++)
            {
                Vector3 a = queuePathPoints[i];
                Vector3 b = queuePathPoints[i + 1];
                accum += Vector3.Distance(a, b);
                if (i + 1 < queuePathPoints.Count - 1 && accum > low + 0.05f && accum < high - 0.05f)
                {
                    corners.Add((accum, b));
                }
            }

            // Seguidor caminha da distância maior (atrás) para a menor (frente)
            for (int i = corners.Count - 1; i >= 0; i--)
            {
                targetPath.Add(corners[i].point);
            }
        }

        private static float CalculateRemainingPathDistance(VoterEntry entry)
        {
            if (entry == null || entry.Transform == null || entry.PathIndex >= entry.Path.Count)
            {
                return 0f;
            }

            float total = Vector3.Distance(entry.Transform.position, entry.Path[entry.PathIndex]);
            for (int i = entry.PathIndex; i < entry.Path.Count - 1; i++)
            {
                total += Vector3.Distance(entry.Path[i], entry.Path[i + 1]);
            }
            return total;
        }

        private static Vector3 GetInitialMoveDirection(VoterEntry entry)
        {
            if (entry == null || entry.Transform == null || entry.Path.Count == 0) return Vector3.forward;
            return GetHorizontalDirection(entry.Transform.position, entry.Path[0], Vector3.forward);
        }

        private static Vector3 GetCurrentMoveDirection(VoterEntry entry)
        {
            if (entry == null || entry.Transform == null || entry.PathIndex >= entry.Path.Count) return Vector3.zero;
            return GetHorizontalDirection(entry.Transform.position, entry.Path[entry.PathIndex], Vector3.zero);
        }

        private static Vector3 GetHorizontalDirection(Vector3 from, Vector3 to, Vector3 fallback)
        {
            Vector3 dir = to - from;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return fallback;
            return dir.normalized;
        }

        private static Quaternion GetLookRotationHorizontal(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return Quaternion.identity;
            return Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        private static string ResolveStateName(Animator animator, params string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                string candidate = candidates[i];
                if (string.IsNullOrEmpty(candidate)) continue;
                int hash = Animator.StringToHash(candidate);
                if (animator.HasState(0, hash)) return candidate;
            }
            return candidates.Length > 0 ? candidates[0] : string.Empty;
        }

        private static void PlayIdleImmediate(VoterEntry entry)
        {
            if (entry.Animator == null || string.IsNullOrEmpty(entry.IdleState)) return;
            if (entry.Animator.HasState(0, entry.IdleHash))
            {
                entry.Animator.Play(entry.IdleHash, 0, entry.IdlePhase);
            }
        }

        private static void PlayIdleCrossFade(VoterEntry entry)
        {
            if (entry.Animator == null || string.IsNullOrEmpty(entry.IdleState)) return;
            if (entry.Animator.HasState(0, entry.IdleHash))
            {
                entry.Animator.CrossFade(entry.IdleHash, 0.2f, 0);
            }
        }

        private static void PlayWalkCrossFade(VoterEntry entry)
        {
            if (entry.Animator == null || string.IsNullOrEmpty(entry.WalkState)) return;
            if (entry.Animator.HasState(0, entry.WalkHash))
            {
                entry.Animator.CrossFade(entry.WalkHash, 0.15f, 0);
            }
        }

        private static void SetRenderersVisible(VoterEntry entry, bool visible)
        {
            if (entry.Renderers == null) return;
            for (int i = 0; i < entry.Renderers.Length; i++)
            {
                if (entry.Renderers[i] != null)
                {
                    entry.Renderers[i].enabled = visible;
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            // Polilinha da fila em L
            Gizmos.color = Color.cyan;
            if (queuePathPoints != null)
            {
                for (int i = 0; i < queuePathPoints.Count; i++)
                {
                    Vector3 p = queuePathPoints[i] + Vector3.up * 0.1f;
                    Gizmos.DrawWireCube(p, Vector3.one * 0.2f);
                    if (i > 0)
                    {
                        Gizmos.DrawLine(queuePathPoints[i - 1] + Vector3.up * 0.1f, p);
                    }
                }
            }

            // Slots dos NPCs
            int count = Mathf.Max(0, queueCount);
            for (int i = 0; i < count; i++)
            {
                SampleQueueSlot(i, out Vector3 slotPos, out _);
                Gizmos.DrawWireSphere(slotPos + Vector3.up * 0.1f, 0.18f);
            }

            // Caminho do slot 0 até a urna
            Gizmos.color = Color.yellow;
            Vector3 prev = queuePathPoints != null && queuePathPoints.Count > 0 ? queuePathPoints[0] : transform.position;
            if (walkToUrnWaypoints != null)
            {
                for (int i = 0; i < walkToUrnWaypoints.Count; i++)
                {
                    Vector3 wp = walkToUrnWaypoints[i];
                    Gizmos.DrawLine(prev + Vector3.up * 0.1f, wp + Vector3.up * 0.1f);
                    Gizmos.DrawWireSphere(wp + Vector3.up * 0.1f, 0.2f);
                    prev = wp;
                }
            }
            Gizmos.DrawLine(prev + Vector3.up * 0.1f, urnStopPosition + Vector3.up * 0.1f);
            Gizmos.DrawWireSphere(urnStopPosition + Vector3.up * 0.1f, 0.28f);

            // Alvo da urna
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(urnLookTarget, 0.18f);
            Gizmos.DrawLine(urnStopPosition + Vector3.up * 1.0f, urnLookTarget);
        }
    }
}
