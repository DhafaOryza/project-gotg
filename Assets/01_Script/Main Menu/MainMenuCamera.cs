using System.Collections;
using UnityEngine;

public class MainMenuCamera : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private Vector3 _startPosition;
    [SerializeField] private Vector3 _endPosition;
    [SerializeField, Min(0f)] private float _moveDuration = 8f;

    [Header("Transition")]
    [SerializeField] private CanvasGroup _blackPanel;
    [SerializeField, Min(0f)] private float _fadeDuration = 1f;

    private void Start()
    {
        transform.position = _startPosition;

        if (_blackPanel != null)
            _blackPanel.alpha = 0f;

        StartCoroutine(MovementLoop());
    }

    private IEnumerator MovementLoop()
    {
        while (true)
        {
            yield return MoveCamera(_startPosition, _endPosition);

            yield return FadeBlackPanel(1f);

            transform.position = _startPosition;

            yield return FadeBlackPanel(0f);
        }
    }

    private IEnumerator MoveCamera(Vector3 from, Vector3 to)
    {
        float elapsed = 0f;
        while (elapsed < _moveDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / _moveDuration);
            transform.position = Vector3.Lerp(from, to, progress);
            yield return null;
        }

        transform.position = to;
    }

    private IEnumerator FadeBlackPanel(float targetAlpha)
    {
        if (_blackPanel == null) yield break;

        float startAlpha = _blackPanel.alpha;
        float elapsed = 0f;

        while (elapsed < _fadeDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / _fadeDuration);
            _blackPanel.alpha = Mathf.Lerp(startAlpha, targetAlpha, progress);
            yield return null;
        }

        _blackPanel.alpha = targetAlpha;
    }
}