using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Mandato.Infrastructure
{
    /// <summary>
    /// Isola temporariamente a cena do gabinete (câmera, áudio, raízes 3D, luzes, volumes,
    /// EventSystems e UIDocuments) enquanto uma cena aditiva de evento interativo (ex: Festa Corporativa,
    /// Debate Presidencial) está em execução, restaurando tudo ao encerrar.
    /// </summary>
    public sealed class AdditiveEventSceneScope
    {
        private readonly Scene cabinetScene;
        private readonly GameObject launcherGo;
        private readonly Transform launcherRoot;

        private Camera mainCam;
        private AudioListener mainListener;
        private bool camWasActive;
        private bool listenerWasEnabled;

        private readonly List<GameObject> disabledCabinetRoots = new List<GameObject>();
        private readonly List<Light> disabledLights = new List<Light>();
        private readonly List<Volume> disabledVolumes = new List<Volume>();
        private readonly List<EventSystem> disabledEventSystems = new List<EventSystem>();
        private readonly List<UIDocument> disabledUiDocs = new List<UIDocument>();

        public Scene LoadedEventScene { get; private set; }
        public bool IsLoaded => LoadedEventScene.IsValid() && LoadedEventScene.isLoaded;

        public AdditiveEventSceneScope(GameObject launcherGameObject)
        {
            cabinetScene = SceneManager.GetActiveScene();
            launcherGo = launcherGameObject;
            launcherRoot = launcherGameObject != null ? launcherGameObject.transform.root : null;
        }

        /// <summary>
        /// Isola o gabinete e carrega <paramref name="targetSceneName"/> de forma aditiva.
        /// Verifica primeiro se a cena existe no Build Settings para falhar cedo e limpo.
        /// </summary>
        public IEnumerator LoadAdditiveAndIsolate(string targetSceneName)
        {
            if (string.IsNullOrEmpty(targetSceneName) || !Application.CanStreamedLevelBeLoaded(targetSceneName))
            {
                Debug.LogError($"[AdditiveEventSceneScope] Cena '{targetSceneName}' não está disponível no Build Settings.");
                yield break;
            }

            // 1. Desativa câmera principal e AudioListener do gabinete
            mainCam = Camera.main;
            mainListener = mainCam != null ? mainCam.GetComponent<AudioListener>() : null;
            camWasActive = mainCam != null && mainCam.gameObject.activeSelf;
            listenerWasEnabled = mainListener != null && mainListener.enabled;

            if (mainListener != null) mainListener.enabled = false;
            if (mainCam != null) mainCam.gameObject.SetActive(false);

            // 2. Desativa raízes 3D do gabinete (exceto a raiz onde o launcher/GameManager reside)
            if (cabinetScene.IsValid() && cabinetScene.isLoaded)
            {
                foreach (var rootGo in cabinetScene.GetRootGameObjects())
                {
                    if (rootGo != null && rootGo != launcherGo && rootGo.transform != launcherRoot && rootGo.activeSelf)
                    {
                        disabledCabinetRoots.Add(rootGo);
                        rootGo.SetActive(false);
                    }
                }
            }

            // 3. Carrega cena do evento de forma aditiva
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(targetSceneName, LoadSceneMode.Additive);
            if (loadOp != null)
            {
                yield return loadOp;
            }

            LoadedEventScene = SceneManager.GetSceneByName(targetSceneName);
            if (!IsLoaded)
            {
                RestoreCabinet();
                yield break;
            }

            SceneManager.SetActiveScene(LoadedEventScene);

            // 4. Desativa luzes direcionais, volumes, EventSystems e UIDocuments fora da cena do evento
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l != null && l.gameObject.scene != LoadedEventScene && l.type == LightType.Directional && l.enabled)
                {
                    disabledLights.Add(l);
                    l.enabled = false;
                }
            }

            foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (v != null && v.gameObject.scene != LoadedEventScene && v.enabled)
                {
                    disabledVolumes.Add(v);
                    v.enabled = false;
                }
            }

            foreach (var es in Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
            {
                if (es != null && es.gameObject.scene != LoadedEventScene && es.enabled)
                {
                    disabledEventSystems.Add(es);
                    es.enabled = false;
                }
            }

            foreach (var doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                if (doc != null && doc.gameObject.scene != LoadedEventScene && doc.enabled && doc.GetComponent<Mandato.UI.PauseMenuPresenter>() == null)
                {
                    disabledUiDocs.Add(doc);
                    doc.enabled = false;
                }
            }
        }

        /// <summary>
        /// Procura um componente que implemente <typeparamref name="T"/> dentro da cena aditiva carregada.
        /// </summary>
        public T FindInEventScene<T>() where T : class
        {
            if (!IsLoaded) return null;

            foreach (var rootGo in LoadedEventScene.GetRootGameObjects())
            {
                if (rootGo == null) continue;
                var candidates = rootGo.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
                for (int i = 0; i < candidates.Length; i++)
                {
                    if (candidates[i] is T match)
                        return match;
                }
            }

            return null;
        }

        /// <summary>
        /// Restaura o gabinete como cena ativa, descarrega a cena aditiva e reativa todos os objetos isolados.
        /// </summary>
        public IEnumerator UnloadAndRestore()
        {
            if (cabinetScene.IsValid() && cabinetScene.isLoaded)
            {
                SceneManager.SetActiveScene(cabinetScene);
            }

            if (IsLoaded)
            {
                AsyncOperation unloadOp = SceneManager.UnloadSceneAsync(LoadedEventScene);
                if (unloadOp != null)
                {
                    yield return unloadOp;
                }
            }

            RestoreCabinet();
        }

        public void RestoreCabinet()
        {
            for (int i = 0; i < disabledCabinetRoots.Count; i++)
            {
                if (disabledCabinetRoots[i] != null) disabledCabinetRoots[i].SetActive(true);
            }
            disabledCabinetRoots.Clear();

            for (int i = 0; i < disabledLights.Count; i++)
            {
                if (disabledLights[i] != null) disabledLights[i].enabled = true;
            }
            disabledLights.Clear();

            for (int i = 0; i < disabledVolumes.Count; i++)
            {
                if (disabledVolumes[i] != null) disabledVolumes[i].enabled = true;
            }
            disabledVolumes.Clear();

            for (int i = 0; i < disabledEventSystems.Count; i++)
            {
                if (disabledEventSystems[i] != null) disabledEventSystems[i].enabled = true;
            }
            disabledEventSystems.Clear();

            for (int i = 0; i < disabledUiDocs.Count; i++)
            {
                if (disabledUiDocs[i] != null) disabledUiDocs[i].enabled = true;
            }
            disabledUiDocs.Clear();

            if (mainCam != null) mainCam.gameObject.SetActive(camWasActive);
            if (mainListener != null) mainListener.enabled = listenerWasEnabled;
        }
    }
}
