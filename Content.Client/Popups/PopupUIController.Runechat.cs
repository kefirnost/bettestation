using Content.Client.Chat.UI;
using Content.Shared.CCVar;
using Content.Shared.Popups;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;

namespace Content.Client.Popups;

public sealed partial class PopupUIController
{
    [Dependency] private IConfigurationManager _cfg = default!;

    private const string ItalicFontPath = "/Fonts/NotoSans/NotoSans-Italic.ttf";
    private const string BoldItalicFontPath = "/Fonts/NotoSans/NotoSans-BoldItalic.ttf";

    private bool _runechat;
    private int _runechatFontSize;
    private float _runechatOutlineScale;

    private void InitializeRunechat()
    {
        _cfg.OnValueChanged(CCVars.ChatRunechat, v => _runechat = v, true);
        _cfg.OnValueChanged(CCVars.ChatRunechatFontSize, v => _runechatFontSize = v, true);
        _cfg.OnValueChanged(CCVars.ChatRunechatOutlineScale, v => _runechatOutlineScale = v, true);
    }

    public static (Font Font, Color Color, float Outline) GetPopupStyle(PopupType type, bool runechat, int fontSize, float outlineScale)
    {
        var (baseSize, color) = type switch
        {
            PopupType.SmallCaution => (10, Color.Red),
            PopupType.Medium => (12, Color.LightGray),
            PopupType.MediumCaution => (12, Color.Red),
            PopupType.Large => (14, Color.LightGray),
            PopupType.LargeCaution => (14, Color.Red),
            _ => (10, Color.White),
        };

        if (!runechat)
        {
            var path = baseSize >= 14 ? BoldItalicFontPath : ItalicFontPath;
            return (RunechatStyle.GetFont(path, baseSize), color, 0f);
        }

        fontSize = Math.Clamp(fontSize, RunechatStyle.MinFontSize, RunechatStyle.MaxFontSize);
        // Keep popups compact and their outline lighter than speech bubbles.
        const float popupScale = 0.85f;
        const float popupOutlineScale = 0.25f;
        var size = Math.Max(1, (int) MathF.Round(RunechatStyle.ScaleSize(baseSize, fontSize) * popupScale));
        var outline = RunechatStyle.GetOutline(size, outlineScale * popupOutlineScale);
        return (RunechatStyle.GetFont(RunechatStyle.FontPath, size), color, outline);
    }
}
