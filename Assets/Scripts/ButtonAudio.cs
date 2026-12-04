using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class ButtonAudio : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, ISubmitHandler
{
    private static AudioSource source;
    private static AudioClip hover;
    private static AudioClip click;
    private Button button;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= AttachToSceneButtons;
        SceneManager.sceneLoaded += AttachToSceneButtons;
    }

    private static void AttachToSceneButtons(Scene scene, LoadSceneMode mode)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Button sceneButton in root.GetComponentsInChildren<Button>(true))
            {
                // Runtime race buttons are cloned from these scene buttons.
                if (!sceneButton.TryGetComponent<ButtonAudio>(out _))
                    sceneButton.gameObject.AddComponent<ButtonAudio>();
            }
        }
    }

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (button.isActiveAndEnabled && button.IsInteractable())
            Play(false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && button.enabled && button.IsInteractable())
            Play(true);
    }

    public void OnSubmit(BaseEventData eventData)
    {
        if (button.enabled && button.IsInteractable())
            Play(true);
    }

    private static void Play(bool activated)
    {
        if (source == null)
        {
            var player = new GameObject("UI Audio");
            DontDestroyOnLoad(player);
            source = player.AddComponent<AudioSource>();
            source.playOnAwake = false;
            hover = Resources.Load<AudioClip>("UIHover");
            click = Resources.Load<AudioClip>("UIClick");
        }

        AudioClip clip = activated ? click : hover;
        if (clip != null)
            source.PlayOneShot(clip, activated ? 0.55f : 0.25f);
    }
}
