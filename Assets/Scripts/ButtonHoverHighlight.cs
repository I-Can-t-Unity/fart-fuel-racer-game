using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class ButtonHoverHighlight : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const float HoverDarkening = 0.20f;
    private Image shade;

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
            // Inactive menu panels and the template buttons cloned by races need this too.
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (!button.TryGetComponent<ButtonHoverHighlight>(out _))
                    button.gameObject.AddComponent<ButtonHoverHighlight>();
            }
        }
    }

    private void Awake()
    {
        var button = GetComponent<Button>();
        var colors = button.colors;
        colors.highlightedColor = colors.normalColor;
        button.colors = colors;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (shade == null)
        {
            var overlay = new GameObject("Hover Shade", typeof(Image), typeof(LayoutElement));
            overlay.GetComponent<LayoutElement>().ignoreLayout = true;
            shade = overlay.GetComponent<Image>();
            shade.raycastTarget = false;
            shade.color = new Color(0f, 0f, 0f, HoverDarkening);

            RectTransform rect = shade.rectTransform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        shade.transform.SetAsLastSibling();
        shade.enabled = true;
    }

    public void OnPointerExit(PointerEventData eventData) => HideShade();

    private void OnDisable() => HideShade();

    private void HideShade()
    {
        if (shade != null)
            shade.enabled = false;
    }
}
