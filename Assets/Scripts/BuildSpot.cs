using System.Collections;
using UnityEngine;

/// <summary>
/// 建造点：地图上可以放塔的位置。
/// 空格子点击 → 花能量按"当前选中的塔型"建造；已有塔点击 → 花能量升级。
/// </summary>
public class BuildSpot : MonoBehaviour
{
    [Header("建造这座塔要花多少能量（没有 BuildManager 时才用）")]
    public int buildCost = 50;

    [Header("要生成的塔预制体")]
    public Tower towerPrefab;

    [Header("升级基础费用")]
    public int upgradeBaseCost = 30;

    [Header("每升一级，费用增长倍率")]
    public float upgradeCostGrowth = 1.6f;

    [Header("空位颜色")]
    public Color emptyColor = new Color(0.35f, 0.35f, 0.35f, 0.55f);

    [Header("空位悬停颜色")]
    public Color hoverColor = new Color(0.25f, 0.9f, 0.45f, 0.75f);

    [Header("已有塔时的颜色")]
    public Color occupiedColor = new Color(0.15f, 0.15f, 0.15f, 0.45f);

    [Header("已有塔时悬停颜色")]
    public Color occupiedHoverColor = new Color(0.9f, 0.75f, 0.2f, 0.7f);

    [Header("能量不足时的闪烁颜色")]
    public Color errorColor = new Color(0.95f, 0.2f, 0.2f, 0.85f);

    private SpriteRenderer sr;
    private Tower currentTower;
    private bool isHovering;

    private Color targetColor;
    private Color currentColor;

    public bool HasTower => currentTower != null;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        currentColor = emptyColor;
        targetColor = emptyColor;
        if (sr != null) sr.color = currentColor;
    }

    /// <summary>颜色平滑过渡：悬停是逐渐变亮，移开是逐渐加深。</summary>
    private void Update()
    {
        if (sr == null) return;

        // 鼠标停在空位上时切换塔型，预览色要立刻跟上
        if (isHovering && !HasTower)
        {
            targetColor = GetPreviewColor();
        }

        if (currentColor != targetColor)
        {
            currentColor = Color.Lerp(currentColor, targetColor, Time.unscaledDeltaTime * 9f);

            // 各通道都足够接近时直接吸附，避免无限逼近
            float diff = Mathf.Abs(currentColor.r - targetColor.r)
                       + Mathf.Abs(currentColor.g - targetColor.g)
                       + Mathf.Abs(currentColor.b - targetColor.b)
                       + Mathf.Abs(currentColor.a - targetColor.a);

            if (diff < 0.02f)
            {
                currentColor = targetColor;
            }

            sr.color = currentColor;
        }
    }

    private void OnMouseEnter()
    {
        isHovering = true;

        if (HasTower)
        {
            if (currentTower != null) currentTower.SetUpgradePreview(true);
            targetColor = GetOccupiedHoverColor();
            return;
        }

        targetColor = GetPreviewColor();
    }

    private void OnMouseExit()
    {
        isHovering = false;

        if (HasTower)
        {
            if (currentTower != null) currentTower.SetUpgradePreview(false);
            targetColor = GetOccupiedColor();
            return;
        }

        targetColor = emptyColor;
    }

    /// <summary>当前选中塔型的代表色。</summary>
    private Color GetSpecColor()
    {
        TowerSpec spec = BuildManager.Instance != null ? BuildManager.Instance.CurrentSpec : null;
        if (spec == null) return hoverColor;

        Color c = spec.color1;
        c.a = 0.85f;
        return c;
    }

    /// <summary>空位悬停：用"即将建造的塔"的颜色提亮一档当预览。</summary>
    private Color GetPreviewColor()
    {
        Color c = Color.Lerp(GetSpecColor(), Color.white, 0.35f);
        c.a = 0.9f;
        return c;
    }

    /// <summary>已建塔的常驻颜色：等级越高，颜色越深越实。</summary>
    private Color GetOccupiedColor()
    {
        if (currentTower == null) return occupiedColor;

        int lv = Mathf.Max(1, currentTower.Level);
        Color c = currentTower.GetLevelColor();

        float depth = 0.45f + 0.12f * (lv - 1);
        c = Color.Lerp(c, Color.black, Mathf.Clamp01(depth));
        c.a = 0.45f + 0.15f * (lv - 1);
        return c;
    }

    /// <summary>已建塔悬停：同色提亮，表示"这里可以升级"。</summary>
    private Color GetOccupiedHoverColor()
    {
        if (currentTower == null) return occupiedHoverColor;

        Color c = Color.Lerp(currentTower.GetLevelColor(), Color.white, 0.25f);
        c.a = 0.8f;
        return c;
    }

    private void OnMouseDown()
    {
        if (GameManager.Instance == null) return;

        // 鼠标正压在 UI 按钮上时，不要穿透到地图上建造
        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        if (HasTower)
        {
            TryUpgrade();
            return;
        }

        TryBuild();
    }

    /// <summary>当前等级的升级费用。</summary>
    public int GetUpgradeCost()
    {
        if (currentTower == null) return 0;
        return Mathf.RoundToInt(upgradeBaseCost * Mathf.Pow(upgradeCostGrowth, currentTower.Level - 1));
    }

    private void TryBuild()
    {
        if (towerPrefab == null) return;

        // 从建造总控取"当前选中的塔型"；没有 BuildManager 时退回自身配置
        TowerSpec spec = BuildManager.Instance != null ? BuildManager.Instance.CurrentSpec : null;
        int cost = spec != null ? spec.cost : buildCost;

        if (!GameManager.Instance.TrySpendEnergy(cost))
        {
            StartCoroutine(FlashError());
            Debug.Log("能量不足！建造需要 " + cost + "，当前 " + GameManager.Instance.Energy);
            return;
        }

        currentTower = Instantiate(towerPrefab, transform.position, Quaternion.identity);

        if (spec != null)
        {
            currentTower.ApplySpec(spec);
        }

        targetColor = GetOccupiedColor();

        AudioManager.PlayBuild();

        string towerName = spec != null ? spec.displayName : "Tower";
        Debug.Log("建造 " + towerName + "，花费 " + cost + "，剩余 " + GameManager.Instance.Energy);
    }

    private void TryUpgrade()
    {
        if (currentTower == null) return;

        if (!currentTower.CanUpgrade)
        {
            Debug.Log("已经是最高等级 " + currentTower.Level + " 级");
            return;
        }

        int cost = GetUpgradeCost();

        if (!GameManager.Instance.TrySpendEnergy(cost))
        {
            StartCoroutine(FlashError());
            Debug.Log("能量不足！升级需要 " + cost + "，当前 " + GameManager.Instance.Energy);
            return;
        }

        currentTower.Upgrade();

        AudioManager.PlayUpgrade();

        // 升级后格子颜色跟着加深，鼠标还停着就用悬停色
        if (isHovering)
        {
            currentTower.SetUpgradePreview(true);
            targetColor = GetOccupiedHoverColor();
        }
        else
        {
            targetColor = GetOccupiedColor();
        }

        Debug.Log("升级到 " + currentTower.Level + " 级，花费 " + cost + "，剩余 " + GameManager.Instance.Energy);
    }

    private IEnumerator FlashError()
    {
        if (sr == null) yield break;

        targetColor = errorColor;
        currentColor = errorColor;
        sr.color = errorColor;

        yield return new WaitForSeconds(0.3f);

        targetColor = HasTower ? GetOccupiedColor() : emptyColor;
    }
}