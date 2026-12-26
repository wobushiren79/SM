using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>晶脉机房。搪瓷外框和按键用九宫格伸缩，矿车插画、开关与宝石独立绘制。</summary>
public sealed partial class MineHud
{
    #region 画布与场景共用的色板
    internal static readonly Color32 Night = new(28, 27, 52, 255);
    internal static readonly Color32 Gold = new(255, 227, 100, 255);
    internal static readonly Color32 Mint = new(37, 243, 174, 255);
    private static readonly Color32 Light = new(255, 249, 237, 255);
    private static readonly Color32 Peach = new(255, 161, 120, 255);
    private static readonly Color32 Ink = new(28, 23, 27, 255);
    private static readonly Color32 Muted = new(92, 78, 76, 255);
    private static readonly Color32 Steel = new(84, 80, 100, 255);
    private static readonly Color32 Rule = new(183, 162, 148, 255);
    private static readonly Color32 Pine = new(13, 100, 59, 255);
    private static readonly Color32 Copper = new(133, 67, 14, 255);
    private static readonly Color32 Coral = new(161, 46, 25, 255);
    private static readonly Color32 Green = new(9, 205, 53, 255);
    #endregion

    #region 晶洞与搪瓷切片
    private enum KeyStyle { Ivory, Row, Orange, Inset, Flat }
    private HudSkin Skin;

    /// <summary>按切片名称绑定一张多精灵图集，不依赖资源导入时的排序。</summary>
    private sealed class HudSkin
    {
        internal readonly Sprite Frame, Vault, Cavern, Screw, Ivory, Row, Orange, Inset;
        internal readonly Sprite Grip, On, Off, Radio, Selected, Gem, Socket;

        /// <summary>启动和局内面板共用 Unity 缓存的精灵，无需创建可读纹理。</summary>
        internal HudSkin()
        {
            var slices = new Dictionary<string, Sprite>();
            foreach (var sprite in Resources.LoadAll<Sprite>("MineHudSkin")) slices.Add(sprite.name, sprite);
            Frame = slices[nameof(Frame)];
            Vault = slices[nameof(Vault)];
            Cavern = slices[nameof(Cavern)];
            Screw = slices[nameof(Screw)];
            Ivory = slices[nameof(Ivory)];
            Row = slices[nameof(Row)];
            Orange = slices[nameof(Orange)];
            Inset = slices[nameof(Inset)];
            Grip = slices[nameof(Grip)];
            On = slices[nameof(On)];
            Off = slices[nameof(Off)];
            Radio = slices[nameof(Radio)];
            Selected = slices[nameof(Selected)];
            Gem = slices[nameof(Gem)];
            Socket = slices[nameof(Socket)];
        }

        /// <summary>无底色的单选项保留透明热区，由子节点绘制选中态。</summary>
        internal Sprite Face(KeyStyle style) => style switch
        {
            KeyStyle.Ivory => Ivory,
            KeyStyle.Row => Row,
            KeyStyle.Orange => Orange,
            KeyStyle.Inset => Inset,
            _ => null
        };
    }

    /// <summary>边框按导入的切片边距绘制，内部区域随目标尺寸拉伸。</summary>
    private static Image Surface(RectTransform rect, Sprite sprite)
    {
        var image = Paint(rect, sprite ? Color.white : Color.clear);
        image.sprite = sprite;
        if (sprite && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
        return image;
    }

    /// <summary>装饰和状态图形全部透传鼠标，位移与按钮面层保持一致。</summary>
    private static Image Detail(Transform parent, Sprite sprite, int x, int y, int width, int height) =>
        Surface(Place(parent, sprite.name, x, y, width, height), sprite);

    /// <summary>浅色的清单行和悬停提示卡。</summary>
    private Image Sheet(RectTransform rect) => Surface(rect, Skin.Row);

    /// <summary>嵌入底板的深色金额槽和滑轨。</summary>
    private Image Inset(Transform parent, int x, int y, int width, int height) =>
        Detail(parent, Skin.Inset, x, y, width, height);

    /// <summary>货架、语言与穿戴项底部的绿色选中标记。</summary>
    private static Image Strip(Transform parent, int x, int y, int width, int height) =>
        Block(parent, x, y, width, height, Green);

    /// <summary>成就槽按进度更换切片，不改变布局。</summary>
    private Image Jewel(Transform parent, int x, int y, int size) =>
        Detail(parent, Skin.Socket, x, y, size, size);

    /// <summary>保持晶洞插画比例，启动和管理页的深色页眉在关闭键左侧提供制作人名单入口。</summary>
    private void Header(RectTransform panel, int width)
    {
        // 工人姓名、商店余额和研究缩放组各自占用不同长度的页眉。
        int x = panel.name switch
        {
            "EquipmentShop" => 244,
            "Equipment" => 88,
            "Research" => 314,
            "Start" => 95,
            _ => width - 159
        };
        var vault = Detail(panel, Skin.Vault, 7, 6, width - 14, 44);
        if (panel.name is "Start" or "Management")
        {
            // 页眉右端距面板边缘 7 像素，关闭键左端距边缘 48 像素。
            vault.raycastPadding = new Vector4(0, 0, 48 - 7, 0);
            Bind(vault.gameObject.AddComponent<Button>(), vault, OpenCredits);
        }
        Detail(panel, Skin.Cavern, x, 6, 120, 43);
        Detail(panel, Skin.Screw, 6, 51, 8, 8);
        Detail(panel, Skin.Screw, width - 14, 51, 8, 8);
    }
    #endregion
}
