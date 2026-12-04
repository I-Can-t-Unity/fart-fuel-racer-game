using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class FuelInventoryUI : MonoBehaviour
{
    public FuelInventory inventory;
    [Tooltip("Offset from the bottom centre of the screen. The default lines the bag up with the speed and fuel gauges.")]
    public Vector2 bottomOffset = new Vector2(0, 20);
    public float slotSize = 80f;
    public float messageSeconds = 1.5f;
    [Tooltip("Offset of messages such as \"BAG FULL\" from the top centre of the screen, clear of the timer in the top right.")]
    public Vector2 messageTopOffset = new Vector2(0, -60);
    public float messageFontSize = 44f;

    static readonly Color EmptySlot = new Color(0, 0, 0, .45f);
    static readonly Color Frame = new Color(1, 1, 1, .9f);

    const float ShieldTimerWidth = 320f;
    static readonly Color ShieldAccent = new Color(.56f, .93f, 1f);

    static readonly Color SwapProtectionAccent = new Color(1f, .79f, .39f);

    RectTransform swapProtectionPanel, swapProtectionFill;
    TMP_Text swapProtectionTime;
    Image[] slotFills;
    GameObject slotsGroup;
    RectTransform shieldTimer, shieldTimeFill;
    TMP_Text shieldTime, hint, message, title;
    float messageUntil;
    float messageShownAt;
    Image messagePlate;
    RectTransform chargeBar;
    bool showChargeBar = true;
    internal bool ShowPickupMessages { get; set; } = true;

    internal void SetChargeBarVisible(bool visible)
    {
        showChargeBar = visible;
        if (chargeBar != null) chargeBar.gameObject.SetActive(visible);
    }

    void Start()
    {
        if (inventory == null)
        {
            enabled = false;
            return;
        }

        Transform hud = DrivingControlsHUD.ContentOf(transform);
        RectTransform bag = NewRect("ColorStreakHUD", hud, bottomOffset, new Vector2(620, 200));
        chargeBar = bag;
        bag.anchorMin = bag.anchorMax = new Vector2(.5f, 0);
        bag.pivot = new Vector2(.5f, 0);
        bag.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .65f);
        bag.GetComponent<Image>().raycastTarget = false;

        title = NewText("Title", bag, new Vector2(0, 76), new Vector2(600, 36), 32, TextAlignmentOptions.Center);
        title.fontStyle = FontStyles.Bold;

        slotsGroup = NewRect("Slots", bag, Vector2.zero, bag.sizeDelta).gameObject;
        int pips = Mathf.Max(1, inventory.maxCharges);
        slotFills = new Image[pips];
        for (int i = 0; i < pips; i++)
        {
            float x = (i - (pips - 1) * .5f) * (slotSize + 30);
            slotFills[i] = NewSlot("Slot" + i, slotsGroup.transform, new Vector2(x, 5));
        }

        shieldTimer = NewRect("ShieldTimer", bag, Vector2.zero, bag.sizeDelta);
        shieldTime = NewText("SecondsLeft", shieldTimer, new Vector2(0, 16), new Vector2(320, 64), 56, TextAlignmentOptions.Center);
        shieldTime.fontStyle = FontStyles.Bold;
        shieldTime.color = ShieldAccent;

        RectTransform timerTrack = NewRect("TimerTrack", shieldTimer, new Vector2(0, -31), new Vector2(ShieldTimerWidth, 10));
        Image trackImage = timerTrack.gameObject.AddComponent<Image>();
        trackImage.color = new Color(1f, 1f, 1f, .25f);
        trackImage.raycastTarget = false;

        shieldTimeFill = NewRect("TimeRemaining", timerTrack, Vector2.zero, timerTrack.sizeDelta);
        shieldTimeFill.anchorMin = shieldTimeFill.anchorMax = shieldTimeFill.pivot = new Vector2(0f, .5f);
        Image timeFillImage = shieldTimeFill.gameObject.AddComponent<Image>();
        timeFillImage.color = ShieldAccent;
        timeFillImage.raycastTarget = false;

        hint = NewText("Hint", bag, new Vector2(0, -72), new Vector2(600, 30), 24, TextAlignmentOptions.Center);
        hint.textWrappingMode = TextWrappingModes.NoWrap;

        // Keep this panel independent of the shield panel, which the tutorial initially hides.
        swapProtectionPanel = NewRect("SwapProtection", hud, bottomOffset + new Vector2(0, 208), new Vector2(380, 62));
        swapProtectionPanel.anchorMin = swapProtectionPanel.anchorMax = new Vector2(.5f, 0f);
        swapProtectionPanel.pivot = new Vector2(.5f, 0f);
        Image protectionPlate = swapProtectionPanel.gameObject.AddComponent<Image>();
        protectionPlate.color = new Color(0, 0, 0, .65f);
        protectionPlate.raycastTarget = false;

        swapProtectionTime = NewText("SecondsLeft", swapProtectionPanel, new Vector2(0, 5), new Vector2(360, 36), 27, TextAlignmentOptions.Center);
        swapProtectionTime.fontStyle = FontStyles.Bold;
        swapProtectionTime.color = SwapProtectionAccent;

        RectTransform protectionTrack = NewRect("TimerTrack", swapProtectionPanel, new Vector2(0, -19), new Vector2(ShieldTimerWidth, 6));
        Image protectionTrackImage = protectionTrack.gameObject.AddComponent<Image>();
        protectionTrackImage.color = trackImage.color;
        protectionTrackImage.raycastTarget = false;

        swapProtectionFill = NewRect("TimeRemaining", protectionTrack, Vector2.zero, protectionTrack.sizeDelta);
        swapProtectionFill.anchorMin = swapProtectionFill.anchorMax = swapProtectionFill.pivot = new Vector2(0f, .5f);
        Image protectionFillImage = swapProtectionFill.gameObject.AddComponent<Image>();
        protectionFillImage.color = SwapProtectionAccent;
        protectionFillImage.raycastTarget = false;
        swapProtectionPanel.gameObject.SetActive(false);

        messagePlate = NewRect("MessagePlate", hud, messageTopOffset + new Vector2(0, 12), new Vector2(600, messageFontSize * 2f)).gameObject.AddComponent<Image>();
        messagePlate.rectTransform.anchorMin = messagePlate.rectTransform.anchorMax = new Vector2(.5f, 1);
        messagePlate.rectTransform.pivot = new Vector2(.5f, 1);
        messagePlate.color = new Color(0, 0, 0, .65f);
        messagePlate.raycastTarget = false;
        messagePlate.enabled = false;
        message = NewText("Message", hud, messageTopOffset, new Vector2(1000, messageFontSize * 1.6f), messageFontSize, TextAlignmentOptions.Center);
        message.rectTransform.anchorMin = message.rectTransform.anchorMax = new Vector2(.5f, 1);
        message.rectTransform.pivot = new Vector2(.5f, 1);
        message.fontStyle = FontStyles.Bold;
        message.outlineWidth = .3f;
        message.outlineColor = Color.black;
        message.textWrappingMode = TextWrappingModes.NoWrap;

        inventory.Changed += Refresh;
        inventory.Announced += ShowMessage;
        Refresh();
        SetChargeBarVisible(showChargeBar);
    }

    void OnDestroy()
    {
        if (inventory == null) return;
        inventory.Changed -= Refresh;
        inventory.Announced -= ShowMessage;
    }

    void Update()
    {
        UpdateSwapProtectionTimer();
        if (shieldTimer.gameObject.activeInHierarchy && inventory.IsShielded)
            UpdateShieldTimer();
        if (messageUntil > 0 && Time.time >= messageUntil)
        {
            message.text = "";
            messageUntil = 0;
            messagePlate.enabled = false;
        }
        // Pop-in: starts 40% bigger and settles in 0.2 s.
        if (messageUntil > 0)
        {
            float t = Mathf.Clamp01((Time.time - messageShownAt) / .2f);
            float scale = Mathf.Lerp(1.4f, 1f, 1f - (1f - t) * (1f - t));
            message.rectTransform.localScale = Vector3.one * scale;
            messagePlate.rectTransform.localScale = new Vector3(scale, 1f, 1f);
        }
    }

    void Refresh()
    {
        bool shielded = inventory.IsShielded;
        slotsGroup.SetActive(!shielded);
        shieldTimer.gameObject.SetActive(shielded);

        if (shielded)
        {
            title.text = "SHIELD ACTIVE";
            title.color = ShieldAccent;
            hint.text = "Blocks car swaps";
            UpdateShieldTimer();
            return;
        }

        title.text = $"SHIELD CHARGE   {inventory.Charges}/{inventory.maxCharges}";
        title.color = Color.white;
        hint.text = $"Your car is {inventory.NameOf(inventory.carFuel)}. Match it to charge.";
        Color mine = inventory.ColorOf(inventory.carFuel);
        for (int i = 0; i < slotFills.Length; i++)
            slotFills[i].color = i < inventory.Charges ? mine : EmptySlot;
    }

    void UpdateShieldTimer()
    {
        float remaining = inventory.ShieldTimeLeft;
        shieldTime.SetText("{0:0}s", Mathf.CeilToInt(remaining));
        float fraction = Mathf.Clamp01(remaining / FuelInventory.ShieldSeconds);
        shieldTimeFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, ShieldTimerWidth * fraction);
    }

    void UpdateSwapProtectionTimer()
    {
        float remaining = inventory.SwapProtectionTimeLeft;
        bool showTimer = remaining > 0f && RaceManager.Instance != null && RaceManager.Instance.IsRacing;
        if (swapProtectionPanel.gameObject.activeSelf != showTimer)
        {
            swapProtectionPanel.gameObject.SetActive(showTimer);
            if (showTimer)
                swapProtectionPanel.SetAsLastSibling();
        }
        if (!showTimer) return;

        swapProtectionTime.SetText("SWAP PROTECTION  {0}s", Mathf.CeilToInt(remaining));
        float fraction = Mathf.Clamp01(remaining / inventory.switchImmunityTime);
        swapProtectionFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, ShieldTimerWidth * fraction);
    }

    void ShowMessage(string text)
    {
        if (!ShowPickupMessages) return;
        message.text = text;
        messageUntil = Time.time + messageSeconds;
        messageShownAt = Time.time;
        // Size the plate to the text, with some padding.
        message.ForceMeshUpdate();
        float width = Mathf.Min(message.preferredWidth + 60f, 1100f);
        messagePlate.rectTransform.sizeDelta = new Vector2(width, messageFontSize * 1.6f + 24f);
        messagePlate.enabled = !string.IsNullOrEmpty(text);
    }

    // A white frame with a coloured square inside; returns the square.
    Image NewSlot(string name, Transform parent, Vector2 position)
    {
        NewImage(name, parent, position, slotSize + 12, Frame);
        return NewImage(name + "Fill", parent, position, slotSize, EmptySlot);
    }

    static Image NewImage(string name, Transform parent, Vector2 position, float size, Color color)
    {
        Image image = NewRect(name, parent, position, Vector2.one * size).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static TMP_Text NewText(string name, Transform parent, Vector2 position, Vector2 size, float fontSize, TextAlignmentOptions alignment)
    {
        TextMeshProUGUI text = NewRect(name, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    static RectTransform NewRect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }
}
