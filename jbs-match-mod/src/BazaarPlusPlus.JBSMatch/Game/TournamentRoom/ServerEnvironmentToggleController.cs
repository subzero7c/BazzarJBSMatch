#pragma warning disable CS0436
#nullable enable
using System;
using BazaarPlusPlus.JBSMatch.Infrastructure;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BazaarPlusPlus.JBSMatch.Game.TournamentRoom;

internal sealed class ServerEnvironmentToggleController : MonoBehaviour
{
    private const string LogCategory = "ServerEnvironmentToggle";
    private const string ObjectName = "JBS_ServerEnvironmentToggle";
    private const float ScanInterval = 0.4f;
    private const float ButtonWidth = 280f;
    private const float ButtonHeight = 58f;
    private const float ButtonGap = 24f;
    private const float VerticalOffset = 74f;

    private RectTransform? _buttonRect;
    private RectTransform? _currentParent;
    private TextMeshProUGUI? _label;
    private float _nextScanTime;

    internal static void Ensure(GameObject host)
    {
        if (host.GetComponent<ServerEnvironmentToggleController>() == null)
            host.AddComponent<ServerEnvironmentToggleController>();
    }

    private void OnEnable()
    {
        JbsConfig.ServerEnvironmentChanged += OnServerEnvironmentChanged;
    }

    private void OnDisable()
    {
        JbsConfig.ServerEnvironmentChanged -= OnServerEnvironmentChanged;
    }

    private void Update()
    {
        if (Time.unscaledTime < _nextScanTime)
            return;

        _nextScanTime = Time.unscaledTime + ScanInterval;
        EnsureToggle();
        RefreshVisual();
    }

    private void OnServerEnvironmentChanged(bool _)
    {
        RefreshVisual();
    }

    private void EnsureToggle()
    {
        var placement = FindTournamentHostOrJoinPlacement();
        if (placement == null)
        {
            if (_buttonRect != null)
                _buttonRect.gameObject.SetActive(false);
            _currentParent = null;
            return;
        }

        var parent = placement.Parent;
        if (_buttonRect == null || _buttonRect.parent != parent || _currentParent != parent)
            CreateButton(parent);

        if (_buttonRect == null)
            return;

        _currentParent = parent;
        _buttonRect.gameObject.SetActive(parent.gameObject.activeInHierarchy);
        _buttonRect.SetAsLastSibling();

        var anchor = placement.Title.rectTransform;
        var anchorCorners = new Vector3[4];
        anchor.GetWorldCorners(anchorCorners);
        var titleTopRight = parent.InverseTransformPoint(anchorCorners[2]);
        var titleBottomRight = parent.InverseTransformPoint(anchorCorners[3]);
        var anchorCenterY = (titleTopRight.y + titleBottomRight.y) * 0.5f;
        var desiredCenterX = titleTopRight.x + ButtonGap + ButtonWidth * 0.5f;
        var maxCenterX = parent.rect.xMax - ButtonWidth * 0.5f - 8f;
        var centerX = Mathf.Min(desiredCenterX, maxCenterX);

        _buttonRect.localPosition = new Vector3(centerX, anchorCenterY - VerticalOffset, 0f);
        _buttonRect.localRotation = Quaternion.identity;
        _buttonRect.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
    }

    private void CreateButton(RectTransform parent)
    {
        if (_buttonRect != null)
            Destroy(_buttonRect.gameObject);

        var go = new GameObject(ObjectName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        _buttonRect = go.GetComponent<RectTransform>();
        _buttonRect.SetParent(parent, worldPositionStays: false);
        _buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
        _buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        _buttonRect.pivot = new Vector2(0.5f, 0.5f);
        _buttonRect.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);

        var image = go.GetComponent<Image>();
        image.raycastTarget = true;

        var outline = go.GetComponent<Outline>();
        outline.effectDistance = new Vector2(2f, -2f);
        outline.useGraphicAlpha = true;

        var button = go.GetComponent<Button>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.transition = Selectable.Transition.ColorTint;
        button.targetGraphic = image;
        button.interactable = true;
        button.colors = new ColorBlock
        {
            normalColor = Color.white,
            highlightedColor = new Color(0.95f, 0.84f, 0.54f, 1f),
            pressedColor = new Color(0.72f, 0.60f, 0.34f, 1f),
            selectedColor = new Color(0.95f, 0.84f, 0.54f, 1f),
            disabledColor = new Color(1f, 1f, 1f, 0.34f),
            colorMultiplier = 1f,
            fadeDuration = 0.08f,
        };
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(OnToggleClicked);

        var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        var labelRect = labelGo.GetComponent<RectTransform>();
        labelRect.SetParent(_buttonRect, worldPositionStays: false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        _label = labelGo.GetComponent<TextMeshProUGUI>();
        _label.alignment = TextAlignmentOptions.Center;
        _label.fontSize = 21f;
        _label.fontStyle = FontStyles.Bold;
        _label.raycastTarget = false;
        _label.textWrappingMode = TextWrappingModes.NoWrap;
        JbsTmpFont.TryApply(_label, "连接正式服本地服");

        JbsLog.Info(LogCategory, $"Attached server environment toggle inside '{parent.name}'");
        RefreshVisual();
    }

    private void OnToggleClicked()
    {
        TournamentRoomPanel.PrepareForServerEnvironmentSwitch();
        JbsConfig.ToggleServerEnvironment();
        TournamentRoomPanel.RefreshAfterServerEnvironmentSwitch();
        RefreshVisual();
    }

    private void RefreshVisual()
    {
        if (_buttonRect == null || _label == null)
            return;

        var production = JbsConfig.IsProductionServer;
        _label.text = production ? "连接：正式服" : "连接：本地服";
        _label.color = production
            ? new Color(1f, 0.92f, 0.70f, 1f)
            : new Color(0.78f, 0.92f, 1f, 1f);

        var image = _buttonRect.GetComponent<Image>();
        if (image != null)
        {
            image.color = production
                ? new Color(0.42f, 0.25f, 0.13f, 0.96f)
                : new Color(0.15f, 0.28f, 0.38f, 0.96f);
        }

        var outline = _buttonRect.GetComponent<Outline>();
        if (outline != null)
        {
            outline.effectColor = production
                ? new Color(1f, 0.68f, 0.34f, 0.9f)
                : new Color(0.36f, 0.74f, 1f, 0.85f);
        }
    }

    private static TournamentHostOrJoinPlacement? FindTournamentHostOrJoinPlacement()
    {
        RectTransform? bestRoot = null;
        var bestScore = float.MinValue;
        foreach (var rect in Resources.FindObjectsOfTypeAll<RectTransform>())
        {
            if (rect == null || !rect.gameObject.activeInHierarchy)
                continue;
            if (!string.Equals(rect.gameObject.name, "Section_HostOrJoin", StringComparison.Ordinal))
                continue;

            var score = 1000f;
            if (rect.GetComponentInParent<Canvas>() != null)
                score += 100f;
            if (rect.Find("Block_Join/Input_Code") != null)
                score += 250f;
            if (rect.Find("Text_Tournament") != null)
                score += 250f;
            if (GetHierarchyPath(rect).Contains("Tournament_Module_P", StringComparison.Ordinal))
                score += 500f;

            if (score > bestScore)
            {
                bestScore = score;
                bestRoot = rect;
            }
        }

        if (bestRoot == null)
            return null;

        var title = FindChildText(bestRoot, "Text_Tournament")
            ?? FindTournamentTitleInside(bestRoot);
        return title == null ? null : new TournamentHostOrJoinPlacement(bestRoot, title);
    }

    private static TextMeshProUGUI? FindChildText(RectTransform root, string childName)
    {
        var child = root.Find(childName);
        return child != null ? child.GetComponent<TextMeshProUGUI>() : null;
    }

    private static TextMeshProUGUI? FindTournamentTitleInside(RectTransform root)
    {
        foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(includeInactive: false))
        {
            var value = (text.text ?? string.Empty).Trim();
            if (string.Equals(value, "锦标赛", StringComparison.Ordinal)
                || string.Equals(value, "Tournament", StringComparison.OrdinalIgnoreCase))
                return text;
        }

        return null;
    }

    private static string GetHierarchyPath(Transform transform)
    {
        var path = transform.name;
        var current = transform.parent;
        while (current != null)
        {
            path = current.name + "/" + path;
            current = current.parent;
        }

        return path;
    }

    private sealed class TournamentHostOrJoinPlacement
    {
        internal TournamentHostOrJoinPlacement(RectTransform parent, TextMeshProUGUI title)
        {
            Parent = parent;
            Title = title;
        }

        internal RectTransform Parent { get; }
        internal TextMeshProUGUI Title { get; }
    }
}
