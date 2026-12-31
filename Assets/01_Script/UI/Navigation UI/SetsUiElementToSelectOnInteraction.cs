using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class SetsUiElementToSelectOnInteraction : MonoBehaviour
{
    [Header("Setup")]
    [SerializeField] private EventSystem eventSystem;
    [SerializeField] private Selectable elementToSelect;

    [Header("Visualization")]
    [SerializeField] private bool showVisualization;
    [SerializeField] private Color navigationColour = Color.cyan;

    [Tooltip("Jumlah frame maksimal menunggu target aktif (mis. jika panel diaktifkan oleh listener onClick lain).")]
    [SerializeField, Min(0)] private int maxWaitFrames = 10;

    void OnDrawGizmos()
    {
        if (!showVisualization)
            return;

        if (elementToSelect == null)
            return;

        Gizmos.color = navigationColour;
        Gizmos.DrawLine(gameObject.transform.position, elementToSelect.gameObject.transform.position);
    }

    private void Reset()
    {
        eventSystem = FindFirstObjectByType<EventSystem>();

        if (eventSystem == null)
            Debug.Log("Did not find an Event System in your scene", this);
    }

    public void JumpToElement()
    {
        if (elementToSelect == null)
        {
            Debug.LogWarning("This should jump where?", this);
            return;
        }

        EventSystem es = ResolveEventSystem();
        if (es == null)
        {
            Debug.LogWarning("This item has no Event System references yet.", this);
            return;
        }

        // Jangan pindahkan seleksi langsung di dalam onClick. Listener onClick lain
        // (mis. PreparePanel.ActivateItemsLoadout) bisa mengaktifkan panel setelah ini,
        // sehingga target masih inactive dan OnSelect pada UIButton tidak terpanggil.
        // Jalankan coroutine di EventSystem (persistent) agar tetap jalan walau
        // tombol sumber dinonaktifkan.
        if (es.isActiveAndEnabled)
            es.StartCoroutine(SelectAfterFrame(es));
        else
            SelectTarget(es);
    }

    private EventSystem ResolveEventSystem()
    {
        if (EventSystem.current != null)
            return EventSystem.current;

        if (eventSystem != null)
            return eventSystem;

        return FindFirstObjectByType<EventSystem>();
    }

    private IEnumerator SelectAfterFrame(EventSystem es)
    {
        // Tunggu sampai semua listener onClick selesai dan panel/target aktif.
        yield return null;

        int waited = 0;
        while (elementToSelect != null &&
               (!elementToSelect.gameObject.activeInHierarchy || !elementToSelect.IsInteractable()) &&
               waited < maxWaitFrames)
        {
            waited++;
            yield return null;
        }

        SelectTarget(es);
    }

    private void SelectTarget(EventSystem fallbackEventSystem)
    {
        if (elementToSelect == null)
            return;

        if (!elementToSelect.gameObject.activeInHierarchy || !elementToSelect.isActiveAndEnabled || !elementToSelect.IsInteractable())
            return;

        EventSystem es = EventSystem.current != null ? EventSystem.current : fallbackEventSystem;
        if (es == null)
            return;

        es.SetSelectedGameObject(null);
        es.SetSelectedGameObject(elementToSelect.gameObject);
    }
}
