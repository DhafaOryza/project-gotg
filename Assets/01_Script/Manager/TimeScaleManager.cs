using UnityEngine;

public static class TimeScaleManager
{
    private static float _baseScale = 1f;
    private static int _freezeCount;
    private static float _freezeScale;

    /// <summary>Set skala waktu dasar (normal = 1, aiming slow-mo = mis. 0.5).</summary>
    public static void SetBaseScale(float scale)
    {
        _baseScale = Mathf.Max(0f, scale);
        Apply();
    }

    /// <summary>Mulai freeze. Wajib dipasangkan dengan PopFreeze().</summary>
    public static void PushFreeze(float scale = 0f)
    {
        _freezeScale = Mathf.Max(0f, scale);
        _freezeCount++;
        Apply();
    }

    /// <summary>Selesai satu freeze. Kalau masih ada freeze lain, waktu tetap beku.</summary>
    public static void PopFreeze()
    {
        if (_freezeCount > 0) _freezeCount--;
        Apply();
    }

    private static void Apply()
    {
        float target = _freezeCount > 0 ? Mathf.Min(_baseScale, _freezeScale) : _baseScale;
        Time.timeScale = target;
        Time.fixedDeltaTime = 0.02f * target;
    }
}
