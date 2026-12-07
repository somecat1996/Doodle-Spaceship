using System;
using UnityEngine;

/// <summary>
/// 纸面背景的可调参数（PaperBackground 的 Inspector 里调）。
/// 长度单位都是世界单位（镜头 orthographic size = 5，即屏幕高 10 单位）。
/// </summary>
[Serializable]
public class PaperSettings
{
    [Header("纹理")]
    [Tooltip("每世界单位多少像素（越高越清晰，生成越慢；宽度超过 4096 像素时自动降低）")]
    public float pixelsPerUnit = 96f;
    [Tooltip("纹理比镜头视野向外多铺多少（世界单位），防止震屏时露底")]
    public float shakePadding = 0.6f;
    [Tooltip("找不到 PlayerController 时使用的纸边内缩距离（应等于 PlayerController.screenMargin）")]
    public float fallbackEdgeInset = 0.3f;
    [Tooltip("随机种子（每页在此基础上偏移）")]
    public int seed = 20261203;

    [Header("纸张噪点")]
    [Tooltip("逐像素颗粒噪点强度")]
    public float grainStrength = 0.025f;
    [Tooltip("低频斑驳强度")]
    public float blotchStrength = 0.018f;
    [Tooltip("斑驳的频率（每世界单位）")]
    public float blotchFrequency = 0.7f;

    [Header("纸边与桌面")]
    public Color deskColor = new Color(0.47f, 0.36f, 0.27f, 1f);
    [Tooltip("下面垫着的纸（本子其余页）的颜色")]
    public Color stackPaperColor = new Color(0.9f, 0.89f, 0.85f, 1f);
    [Tooltip("露出的下层纸页数量")]
    public int stackPages = 2;
    [Tooltip("每层下层纸的偏移（世界单位，向右下）")]
    public Vector2 stackOffset = new Vector2(0.06f, -0.06f);
    [Tooltip("纸的投影偏移")]
    public Vector2 shadowOffset = new Vector2(0.05f, -0.08f);
    [Tooltip("投影的柔和宽度")]
    public float shadowSoftness = 0.22f;
    [Range(0f, 1f)] public float shadowStrength = 0.45f;
    [Tooltip("纸内侧靠边处的变暗宽度")]
    public float innerEdgeWidth = 0.08f;
    [Range(0f, 1f)] public float innerEdgeDarken = 0.08f;

    [Header("第 1 页：方格纸")]
    public Color gridPaper = new Color(0.975f, 0.978f, 0.968f, 1f);
    public Color gridLine = new Color(0.55f, 0.73f, 0.93f, 0.45f);
    public Color gridMajorLine = new Color(0.45f, 0.65f, 0.9f, 0.7f);
    public float gridCell = 0.5f;
    [Tooltip("每隔几格画一条粗线")]
    public int gridMajorEvery = 5;
    [Tooltip("线宽（像素）")]
    public float gridLineWidthPx = 1.3f;

    [Header("第 2 页：横线纸")]
    public Color linedPaper = new Color(0.985f, 0.98f, 0.962f, 1f);
    public Color linedLine = new Color(0.5f, 0.68f, 0.9f, 0.65f);
    public Color linedMargin = new Color(0.92f, 0.33f, 0.36f, 0.75f);
    public float lineSpacing = 0.6f;
    [Tooltip("第一条横线离纸上沿的距离")]
    public float lineTopGap = 1.1f;
    [Tooltip("红色边距线离纸左沿的距离")]
    public float marginX = 1.5f;
    public float linedLineWidthPx = 1.6f;
    [Tooltip("左侧活页孔数量（0 = 不画）")]
    public int punchHoles = 3;
    public float punchHoleRadius = 0.16f;

    [Header("第 3 页：草稿纸")]
    public Color scratchPaper = new Color(0.968f, 0.94f, 0.83f, 1f);
    public Color graphite = new Color(0.3f, 0.3f, 0.36f, 1f);
    [Tooltip("被擦掉的算式数量")]
    public int erasedFormulas = 16;
    [Range(0f, 1f)] public float erasedAlpha = 0.2f;
    [Tooltip("被划掉的算式数量")]
    public int crossedFormulas = 4;
    [Range(0f, 1f)] public float crossedAlpha = 0.28f;
    [Tooltip("橡皮擦痕数量")]
    public int smudges = 7;
    [Range(0f, 1f)] public float smudgeAlpha = 0.09f;

    [Header("第 4 页：试卷背面")]
    public Color examPaper = new Color(0.99f, 0.99f, 0.985f, 1f);
    [Tooltip("试卷上的红笔批改痕迹（只在 Page4Options.RedPenBoss 打开时画）")]
    public Color examRedMark = new Color(0.85f, 0.2f, 0.2f, 1f);
    [Range(0f, 1f)] public float examRedMarkAlpha = 0.3f;
    public Color examPrint = new Color(0.25f, 0.27f, 0.36f, 1f);
    [Tooltip("透过来的印刷内容的浓度")]
    [Range(0f, 1f)] public float bleedAlpha = 0.17f;
    [Tooltip("透印的模糊半径（像素）")]
    public int bleedBlurPx = 2;
    [Tooltip("透出来的题目数量")]
    public int examQuestions = 6;
}
