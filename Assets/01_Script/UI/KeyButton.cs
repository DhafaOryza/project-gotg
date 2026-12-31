using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class KeyButton : MonoBehaviour
{
    [Header("Input Reference")]
    [SerializeField] private InputActionAsset inputReference;
    [SerializeField] private string inputActionMapName = "UI";

    // Composite Part is selected in the KeyButton custom Inspector for Vector2 actions.
    [SerializeField] private string inputActionName;

    [SerializeField] private bool requireUIInputMode = true;
    [SerializeField] private Button currentButton;


    [SerializeField] private string compositePartName;
    [SerializeField, Range(0.1f, 0.95f)] private float compositePartThreshold = 0.5f;

    private bool actionEnabledByThisComponent;
    private InputAction subscribedAction;

    private void Awake()
    {
        if (currentButton == null)
            currentButton = GetComponent<Button>();
    }

    private void OnEnable()
    {
        BindInputAction();
    }

    private void OnDisable()
    {
        UnbindInputAction();
    }

    private void OnValidate()
    {
        if (currentButton == null)
            currentButton = GetComponent<Button>();
    }

    private void BindInputAction()
    {
        UnbindInputAction();

        if (inputReference == null)
        {
            Debug.LogWarning($"[{nameof(KeyButton)}] Input Reference belum dipasang pada {name}.", this);
            return;
        }

        InputActionMap actionMap = inputReference.FindActionMap(inputActionMapName, false);
        if (actionMap == null)
        {
            Debug.LogWarning($"[{nameof(KeyButton)}] Action Map '{inputActionMapName}' tidak ditemukan di {name}.", this);
            return;
        }

        subscribedAction = actionMap.FindAction(inputActionName, false);
        if (subscribedAction == null)
        {
            Debug.LogWarning($"[{nameof(KeyButton)}] Input Action '{inputActionName}' tidak ditemukan di map '{inputActionMapName}'.", this);
            return;
        }

        subscribedAction.performed += HandleInputPerformed;
        if (!subscribedAction.enabled)
        {
            subscribedAction.Enable();
            actionEnabledByThisComponent = true;
        }
    }

    private void UnbindInputAction()
    {
        if (subscribedAction != null)
            subscribedAction.performed -= HandleInputPerformed;

        if (actionEnabledByThisComponent)
            subscribedAction.Disable();

        subscribedAction = null;
        actionEnabledByThisComponent = false;
    }

    private void HandleInputPerformed(InputAction.CallbackContext context)
    {
        if (!MatchesSelectedCompositePart(context))
            return;

        bool uiInputActive = PlayerUI.Instance != null && PlayerUI.Instance.IsUIInputActive;
        if (requireUIInputMode && PlayerUI.Instance != null && !uiInputActive)
            return;

        if (currentButton == null || !currentButton.isActiveAndEnabled || !currentButton.interactable)
            return;

        // Kalau tombol ini sedang dipilih, PlayerUI.HandleUISubmit sudah mengeksekusi Submit untuknya.
        // Jangan dieksekusi dua kali.
        if (uiInputActive &&
            EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject == currentButton.gameObject)
            return;

        SubmitCurrentButton();
    }

    /// <summary>
    /// Mengirim event Submit ke GameObject tombol, bukan sekadar memanggil onClick.
    /// Dengan begitu Button.OnSubmit (yang men-trigger onClick) dan handler ISubmitHandler lain
    /// seperti UIButton.OnSubmit ikut terpanggil.
    /// </summary>
    private void SubmitCurrentButton()
    {
        if (currentButton == null)
            return;

        var eventData = new BaseEventData(EventSystem.current);
        ExecuteEvents.Execute(currentButton.gameObject, eventData, ExecuteEvents.submitHandler);
    }


    private bool MatchesSelectedCompositePart(InputAction.CallbackContext context)
    {
        if (string.IsNullOrEmpty(compositePartName))
            return true;

        Vector2 navigateValue;
        try
        {
            navigateValue = context.ReadValue<Vector2>();
        }
        catch (System.InvalidOperationException)
        {
            return false;
        }

        switch (compositePartName.ToLowerInvariant())
        {
            case "up":
                return navigateValue.y >= compositePartThreshold;
            case "down":
                return navigateValue.y <= -compositePartThreshold;
            case "left":
                return navigateValue.x <= -compositePartThreshold;
            case "right":
                return navigateValue.x >= compositePartThreshold;
            default:
                return false;
        }
    }
}

