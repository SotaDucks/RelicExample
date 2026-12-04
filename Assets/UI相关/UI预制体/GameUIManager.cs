using System;
using DistantLands.Cozy;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[AddComponentMenu("Kaoru/Game UI Manager")]
public sealed class GameUIManager : MonoBehaviour
{
    public enum MoonPhase
    {
        [InspectorName("新月")] NewMoon = (int)CozySatelliteModule.MoonPhase.newMoon,
        [InspectorName("娥眉月")] WaxingCrescent = (int)CozySatelliteModule.MoonPhase.waxingCrescent,
        [InspectorName("上弦月")] FirstQuarter = (int)CozySatelliteModule.MoonPhase.firstQuarter,
        [InspectorName("盈凸月")] WaxingGibbous = (int)CozySatelliteModule.MoonPhase.waxingGibbous,
        [InspectorName("满月")] FullMoon = (int)CozySatelliteModule.MoonPhase.fullMoon,
        [InspectorName("亏凸月")] WaningGibbous = (int)CozySatelliteModule.MoonPhase.waningGibbous,
        [InspectorName("下弦月")] ThirdQuarter = (int)CozySatelliteModule.MoonPhase.thirdQuarter,
        [InspectorName("残月")] WaningCrescent = (int)CozySatelliteModule.MoonPhase.waningCrescent
    }

    private const int PhaseCount = 8;
    private const int LunarCycleDays = 28;

    [Header("月相")]
    [InspectorName("手动预览月相")]
    [Tooltip("勾选后在运行中显示指定月相。编辑时始终使用预览月相。")]
    [SerializeField] private bool previewMoonPhase;
    [InspectorName("预览月相")]
    [SerializeField] private MoonPhase moonPhase = MoonPhase.WaxingGibbous;
    [InspectorName("血月配色")]
    [SerializeField] private bool bloodMoon;
    [InspectorName("COZY 月相来源")]
    [Tooltip("留空时自动查找场景中的 COZY 月相模块。")]
    [SerializeField] private CozySatelliteModule moonSource;
    [InspectorName("每游戏日秒数")]
    [Tooltip("场景中没有 COZY 时钟时，一个游戏日对应的游戏运行秒数。")]
    [Min(1f)] [SerializeField] private float secondsPerGameDay = 120f;

    [Header("3D 月亮")]
    [InspectorName("月相过渡时长（秒）")]
    [Tooltip("运行时切换月相所用的实际秒数。设为 0 立即切换。")]
    [Min(0f)] [SerializeField] private float moonTransitionSeconds = 2f;
    [InspectorName("月亮像素格数")]
    [Tooltip("月亮渲染纹理每边的像素数。数值越小，画面上的像素块越大。")]
    [Range(HudMoonGraphic.MinPixelResolution, HudMoonGraphic.MaxPixelResolution)]
    [SerializeField] private int moonPixelResolution = 36;

    [Header("生命")]
    [InspectorName("手动预览生命")]
    [Tooltip("勾选后在运行中使用下方预览数值。编辑时始终使用预览数值。")]
    [SerializeField] private bool previewHealth;
    [InspectorName("主角生命来源")]
    [Tooltip("留空时自动寻找唯一同时带有 KaoruTopDownController 和 KaoruHealth 的角色。")]
    [SerializeField] private KaoruHealth playerHealth;
    [InspectorName("最大生命值")]
    [Min(0f)] [SerializeField] private float maxHealth = 100f;
    [InspectorName("当前生命值")]
    [Min(0f)] [SerializeField] private float currentHealth = 100f;

    [Header("耐力")]
    [InspectorName("最大耐力值")]
    [Min(0f)] [SerializeField] private float maxStamina = 100f;
    [InspectorName("当前耐力值")]
    [Min(0f)] [SerializeField] private float currentStamina = 100f;

    [SerializeField, HideInInspector] private Image moonImage;
    [SerializeField, HideInInspector] private HudMoonGraphic moonGraphic;
    [SerializeField, HideInInspector] private Sprite[] moonSprites;
    [SerializeField, HideInInspector] private Sprite[] bloodMoonSprites;
    [SerializeField, HideInInspector] private Image healthFill;
    [SerializeField, HideInInspector] private Image staminaFill;

    private CozySatelliteModule sceneMoonSource;
    private CozyTimeModule sceneClock;
    private KaoruHealth scenePlayerHealth;

    private void OnEnable()
    {
        if (Application.IsPlaying(gameObject))
        {
            sceneMoonSource = FindFirstObjectByType<CozySatelliteModule>();
            CozyWeather weather = CozyWeather.instance;
            sceneClock = weather ? weather.timeModule : null;
            scenePlayerHealth = FindPlayerHealth();
        }

        RefreshDisplay();
    }

    private void LateUpdate()
    {
        RefreshDisplay();
    }

    public void SetStamina(float current, float maximum)
    {
        maxStamina = NonNegative(maximum);
        currentStamina = Mathf.Min(NonNegative(current), maxStamina);
        SetFill(staminaFill, currentStamina, maxStamina);
    }

    private void RefreshDisplay()
    {
        RefreshMoon();
        bool playing = Application.IsPlaying(gameObject);

        KaoruHealth health = playerHealth ? playerHealth : scenePlayerHealth;
        if (playing && !previewHealth && health)
            SetFill(healthFill, health.CurrentHealth, health.MaxHealth);
        else
            SetFill(healthFill, currentHealth, maxHealth);

        SetFill(staminaFill, currentStamina, maxStamina);
    }

    internal void RefreshMoon()
    {
        bool playing = Application.IsPlaying(gameObject);
        MoonPhase phase = playing && !previewMoonPhase ? GetGameMoonPhase() : moonPhase;
        if (moonGraphic)
        {
            moonGraphic.RenderPhase(phase, bloodMoon, playing ? moonTransitionSeconds : 0f, moonPixelResolution);
            return;
        }

        Sprite[] sprites = bloodMoon ? bloodMoonSprites : moonSprites;
        if (moonImage && sprites != null && (uint)phase < (uint)sprites.Length)
            moonImage.sprite = sprites[(int)phase];
    }

    private MoonPhase GetGameMoonPhase()
    {
        CozySatelliteModule source = moonSource ? moonSource : sceneMoonSource;
        if (HasMoonCycle(source))
            return (MoonPhase)source.GetMoonPhase();

        double gameDay = sceneClock && sceneClock.perennialProfile
            ? sceneClock.AbsoluteDay + (double)(float)sceneClock.currentTime
            : Time.timeAsDouble / secondsPerGameDay;
        return GetFallbackMoonPhase(gameDay);
    }

    private static MoonPhase GetFallbackMoonPhase(double gameDay)
    {
        double dayInCycle = gameDay - Math.Floor(gameDay / LunarCycleDays) * LunarCycleDays;
        int phaseOffset = (int)(dayInCycle * PhaseCount / LunarCycleDays);
        return (MoonPhase)(((int)MoonPhase.WaxingGibbous + phaseOffset) % PhaseCount);
    }

    private static bool HasMoonCycle(CozySatelliteModule source)
    {
        if (!source || !source.isActiveAndEnabled || source.satellites == null ||
            (uint)source.mainMoon >= (uint)source.satellites.Length)
            return false;

        CozyWeather weather = source.weatherSphere;
        var moon = source.satellites[source.mainMoon];
        return weather && weather.timeModule && weather.timeModule.perennialProfile &&
               moon && moon.rotationPeriod > 0;
    }

    private static KaoruHealth FindPlayerHealth()
    {
        KaoruHealth result = null;
        foreach (var player in FindObjectsByType<KaoruTopDownController>(FindObjectsSortMode.None))
        {
            if (!player.isActiveAndEnabled || !player.TryGetComponent(out KaoruHealth health))
                continue;
            if (result)
                return null;
            result = health;
        }

        return result;
    }

    private static void SetFill(Image image, float current, float maximum)
    {
        if (image)
            image.fillAmount = maximum > 0f ? Mathf.Clamp01(current / maximum) : 0f;
    }

    private static float NonNegative(float value)
    {
        return float.IsFinite(value) ? Mathf.Max(0f, value) : 0f;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        secondsPerGameDay = Mathf.Max(1f, NonNegative(secondsPerGameDay));
        moonTransitionSeconds = NonNegative(moonTransitionSeconds);
        maxHealth = NonNegative(maxHealth);
        currentHealth = Mathf.Min(NonNegative(currentHealth), maxHealth);
        maxStamina = NonNegative(maxStamina);
        currentStamina = Mathf.Min(NonNegative(currentStamina), maxStamina);

        // OnValidate can run off the main thread during import.
        UnityEditor.EditorApplication.delayCall -= RefreshEditorPreview;
        UnityEditor.EditorApplication.delayCall += RefreshEditorPreview;
    }

    private void RefreshEditorPreview()
    {
        if (this && isActiveAndEnabled)
            RefreshDisplay();
    }
#endif
}
