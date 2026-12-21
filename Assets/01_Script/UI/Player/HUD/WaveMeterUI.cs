using UnityEngine;
using System.Collections.Generic;
using UnityEngine.UI;

public class WaveMeterUI : MonoBehaviour
{
    [Header("Progress Bar Reference")]
    [SerializeField] private Image progressBarFill;

    [Header("Wave Marker")]
    [SerializeField] private RectTransform flagContainer;
    [SerializeField] private GameObject flagMarkerPrefabs;

    private WaveController waveController;
    private readonly List<GameObject> activeFlags = new List<GameObject>();

    private void Awake()
    {
        waveController = GameManager.Instance?.waveController;

        if (progressBarFill != null)
            progressBarFill.fillAmount = 0f;
    }

    private void OnEnable()
    {
        waveController = GameManager.Instance?.waveController;
        SetupFlagMarker();
    }

    private void OnDisable()
    {
        ClearFlags();
    }

    private void Update()
    {
        if (waveController == null)
        {
            waveController = GameManager.Instance?.waveController;
            if (waveController == null)
                return;
        }

        float progress = 0f;

        if (waveController.IsWaveRunning)
        {
            if (waveController.IsWaveTransitioning)
            {
                // Saat jeda antar wave: freeze progres pada titik sebelum gate aktif.
                progress = waveController.GetTotalNightProgress();
            }
            else if (waveController.IsClearingEnemies)
            {
                // Semua wave selesai, sedang menunggu sisa musuh dibersihkan: penuh.
                progress = 1f;
            }
            else
            {
                progress = waveController.GetTotalNightProgress();
            }
        }

        if (progressBarFill != null)
            progressBarFill.fillAmount = Mathf.Clamp01(progress);
    }

    public void SetupFlagMarker()
    {
        ClearFlags();

        if (flagMarkerPrefabs == null)
        {
            Debug.LogWarning($"[WaveMeterUI] Variabel flagMarkerPrefabs kosong di GameObject: '{gameObject.name}'! Melewati spawn bendera.", this);
            return;
        }

        if (flagContainer == null)
        {
            Debug.LogWarning($"[WaveMeterUI] Variabel flagContainer kosong di GameObject: '{gameObject.name}'!", this);
            return;
        }

        waveController = GameManager.Instance?.waveController;
        var waveData = waveController?.GetWaveData();
        if (waveData == null || waveData.waveEnemies == null || waveData.waveEnemies.Count == 0)
        {
            Debug.LogWarning("[WaveMeterUI] waveData masih KOSONG saat SetupFlagMarker dipanggil!");
            return;
        }

        int totalWaves = waveData.waveEnemies.Count;

        for (int i = 1; i <= totalWaves; i++)
        {
            float wavePercentage = (float)i / totalWaves;

            GameObject flag = Instantiate(flagMarkerPrefabs, flagContainer);
            activeFlags.Add(flag);

            flag.transform.localPosition = Vector3.zero;
            flag.transform.localScale = Vector3.one;

            if (progressBarFill != null && progressBarFill.type == Image.Type.Filled && progressBarFill.fillMethod == Image.FillMethod.Radial360)
            {
                float angle = wavePercentage * 360f;
                flag.transform.localRotation = Quaternion.Euler(0f, 0f, -angle);
            }
        }
    }

    public void ResetWaveMeter()
    {
        ClearFlags();
        if (progressBarFill != null)
            progressBarFill.fillAmount = 0f;
    }

    public void ClearFlags()
    {
        for (int i = activeFlags.Count - 1; i >= 0; i--)
        {
            if (activeFlags[i] != null)
                Destroy(activeFlags[i]);
        }
        activeFlags.Clear();
    }
}
