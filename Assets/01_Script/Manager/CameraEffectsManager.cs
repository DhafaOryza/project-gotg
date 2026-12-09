using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

public class CameraEffectsManager : MonoBehaviour
{
    [Header("Effect Settings")]
    [SerializeField] private bool _enableShake = true;
    [SerializeField] private bool _enableFreeze = true;

    [Header("On Entity Damaged")]
    [SerializeField, Min(0f)] private float _damageShakeAmplitude = 1.5f;
    [SerializeField, Min(0f)] private float _damageShakeFrequency = 2f;
    [SerializeField, Min(0f)] private float _damageShakeDuration = 0.2f;
    [SerializeField, Min(0f)] private float _damageFreezeDuration = 0.05f;

    private CinemachineBasicMultiChannelPerlin _noise;
    private Coroutine _shakeRoutine;
    private Coroutine _freezeRoutine;
    private float _freezeEndTime;

    public static CameraEffectsManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[CameraEffectsManager] Lebih dari satu instance di scene.");
            return;
        }

        Instance = this;
        _noise = FindCameraNoise();

        if (SettingsManager.Instance != null)
        {
            SetShakeEnabled(SettingsManager.Instance.ShakeEnabled);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Called by SettingsManager when the shake preference changes.</summary>
    public void SetShakeEnabled(bool enabled)
    {
        _enableShake = enabled;
        _enableFreeze = enabled;
    }
    
    /// <summary>
    /// Triggers shake and freeze with the standard "entity took damage" settings.
    /// </summary>
    public void PlayDamageEffect()
    {
        if (_enableFreeze)
            PlayHitStop(_damageFreezeDuration);

        PlayHitShake();
    }

    /// <summary>Triggers the standard camera shake without applying hit freeze.</summary>
    public void PlayHitShake()
    {
        if (_enableShake)
            Shake(_damageShakeAmplitude, _damageShakeFrequency, _damageShakeDuration);
    }

    /// <summary>
    /// Triggers a stronger shake and freeze, e.g. for a heavy hit or death.
    /// </summary>
    public void PlayHeavyHitEffect()
    {
        if (_enableFreeze)
            PlayHitStop(_damageFreezeDuration * 2f);

        if (_enableShake)
            Shake(_damageShakeAmplitude * 2f, _damageShakeFrequency * 1.5f, _damageShakeDuration * 1.5f);
    }

    public void PlayHitStop(float duration)
    {
        if (duration <= 0f || !gameObject.activeInHierarchy) return;

        _freezeEndTime = Mathf.Max(_freezeEndTime, Time.realtimeSinceStartup + duration);

        if (_freezeRoutine == null)
        {
            // Route freeze through TimeScaleManager so it composes with aim slow-mo/pause.
            TimeScaleManager.PushFreeze(0f);
            _freezeRoutine = StartCoroutine(FreezeRoutine());
        }
    }

    private CinemachineBasicMultiChannelPerlin FindCameraNoise()
    {
        CinemachineCamera camera = GetComponent<CinemachineCamera>();
        if (camera == null)
            camera = Object.FindAnyObjectByType<CinemachineCamera>();

        return camera != null
            ? camera.GetComponent<CinemachineBasicMultiChannelPerlin>()
            : null;
    }

    private void Shake(float amplitude, float frequency, float duration)
    {
        if (duration <= 0f || amplitude <= 0f || !gameObject.activeInHierarchy) return;

        if (_noise == null)
            _noise = FindCameraNoise();

        if (_noise == null)
        {
            Debug.LogWarning("[CameraEffectsManager] CinemachineBasicMultiChannelPerlin tidak ditemukan.", this);
            return;
        }

        if (_shakeRoutine != null)
            StopCoroutine(_shakeRoutine);

        _shakeRoutine = StartCoroutine(ShakeRoutine(amplitude, frequency, duration));
    }

    private IEnumerator ShakeRoutine(float amplitude, float frequency, float duration)
    {
        while (Time.timeScale == 0f)
            yield return null;

        _noise.AmplitudeGain = amplitude;
        _noise.FrequencyGain = frequency;

        yield return new WaitForSecondsRealtime(duration);

        float decayDuration = duration * 0.3f;
        float elapsed = 0f;
        while (elapsed < decayDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            _noise.AmplitudeGain = Mathf.Lerp(amplitude, 0f, elapsed / decayDuration);
            yield return null;
        }

        _noise.AmplitudeGain = 0f;
        _noise.FrequencyGain = 0f;
        _shakeRoutine = null;
    }

    private IEnumerator FreezeRoutine()
    {
        while (Time.realtimeSinceStartup < _freezeEndTime)
            yield return null;

        _freezeRoutine = null;
        _freezeEndTime = 0f;
        TimeScaleManager.PopFreeze();
    }

    private void OnDisable()
    {
        if (_shakeRoutine != null)
        {
            StopCoroutine(_shakeRoutine);
            _shakeRoutine = null;
        }

        if (_noise != null)
        {
            _noise.AmplitudeGain = 0f;
            _noise.FrequencyGain = 0f;
        }

        if (_freezeRoutine != null)
        {
            StopCoroutine(_freezeRoutine);
            _freezeRoutine = null;
            _freezeEndTime = 0f;
            TimeScaleManager.PopFreeze();
        }
    }
}