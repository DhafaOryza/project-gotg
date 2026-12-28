using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public class PlayerController : MonoBehaviour
{
    private static readonly string[] ControllerControlNames =
    {
        "buttonSouth",
        "buttonEast",
        "buttonWest",
        "buttonNorth",
        "leftShoulder",
        "rightShoulder",
        "select",
        "start",
        "leftStickPress",
        "rightStickPress",
        "leftTrigger",
        "rightTrigger",
        "up",
        "down",
        "left",
        "right"
    };

    [Header("Input Actions")]
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private string actionMapName = "Player";
    [SerializeField] private string controllerBindingGroup = "Controller";
    [SerializeField] private string keyboardBindingGroup = "Keyboard";

    [Header("Movement")]
    [SerializeField] private float stopDistance = 0.1f;

    [SerializeField, Range(0f, 1f)] private float movementDeadzone = 0.15f;
    [SerializeField] private bool negativeScaleFacesRight = true;

    [Header("Skill Settings & AttackPoint")]
    [SerializeField] private Transform attackPoint;

    [Header("Skill Keys")]
    public KeyCode skill1 = KeyCode.Q;
    public KeyCode skill2 = KeyCode.W;
    public KeyCode skill3 = KeyCode.E;
    public KeyCode skill4 = KeyCode.R;

    [Header("Interact Key")]
    public KeyCode interact = KeyCode.F;

    [Header("Interact Settings")]
    [SerializeField] private float interactRange = 2f;
    [SerializeField] private LayerMask interactLayers = ~0;

    private const int SkillSlotCount = 4;

    private InputActionAsset runtimeInputActions;
    private InputActionMap playerActionMap;
    private string activeBindingGroup;
    private InputDevice currentController;
    private InputAction moveAction;
    private InputAction interactAction;
    private InputAction cancelAction;
    private readonly InputAction[] skillActions = new InputAction[SkillSlotCount];
    private readonly InputAction[] itemActions = new InputAction[SkillSlotCount];


    private PlayerBaseEntity playerEntity;
    private GameObject playerObject;
    private Rigidbody playerRb;

    private float targetX;
    private bool hasTarget;
    private float facingDirection = 1f;
    private bool gameplayInputEnabled = true;

    // Buffer untuk OverlapSphereNonAlloc supaya tidak membuat array baru tiap interact.
    private readonly Collider[] interactBuffer = new Collider[16];

    public bool IsMoving => hasTarget;
    public InputActionAsset RuntimeInputActions => runtimeInputActions;
    public InputDevice CurrentController => currentController;
    public bool IsUsingController => currentController is Gamepad;
    /// <summary>Arah hadap untuk preview raycast di editor (mengikuti flip scale player).</summary>
    public Vector2 EditorFacingAim =>
        (playerObject != null && playerObject.transform.localScale.x < 0f) == negativeScaleFacesRight
            ? Vector2.right
            : Vector2.left;

    private void OnEnable()
    {
        InputSystem.onDeviceChange += HandleDeviceChange;
        KeybindManager.OnOverridesChanged += ApplyKeybindOverrides;
        InputSystem.onEvent += HandleInputEvent;
        SelectInitialController();
        InitializeInputActions();
    }

    private void OnDisable()
    {
        InputSystem.onDeviceChange -= HandleDeviceChange;
        KeybindManager.OnOverridesChanged -= ApplyKeybindOverrides;
        InputSystem.onEvent -= HandleInputEvent;

        if (playerActionMap != null)
        {
            if (moveAction != null) moveAction.Disable();
            if (interactAction != null) interactAction.performed -= HandleInteract;
            if (cancelAction != null) cancelAction.performed -= HandleCancel;
            foreach (var action in skillActions)
            {
                if (action == null) continue;
                action.started -= HandleSkillStarted;
            }

            foreach (var action in itemActions)
            {
                if (action != null) action.performed -= HandleItemPerformed;
            }

            playerActionMap.Disable();
        }

        if (runtimeInputActions != null)
            Destroy(runtimeInputActions);

        runtimeInputActions = null;
        playerActionMap = null;
        activeBindingGroup = null;
        currentController = null;
        moveAction = null;
        interactAction = null;
        cancelAction = null;
        System.Array.Clear(skillActions, 0, skillActions.Length);
        System.Array.Clear(itemActions, 0, itemActions.Length);
    }

    private void InitializeInputActions()
    {
        if (inputActions == null)
        {
            Debug.LogError("[PlayerController] Input Actions asset belum di-assign.", this);
            return;
        }

        runtimeInputActions = Instantiate(inputActions);
        playerActionMap = runtimeInputActions.FindActionMap(actionMapName, false);

        if (playerActionMap == null)
        {
            Debug.LogError($"[PlayerController] Action Map '{actionMapName}' tidak ditemukan.", this);
            Destroy(runtimeInputActions);
            runtimeInputActions = null;
            return;
        }

        moveAction = playerActionMap.FindAction("Move", false);
        interactAction = playerActionMap.FindAction("Interact", false);
        cancelAction = playerActionMap.FindAction("Cancel", false);
        if (interactAction != null)
            interactAction.performed += HandleInteract;

        if (cancelAction != null)
            cancelAction.performed += HandleCancel;

        for (int slot = 0; slot < SkillSlotCount; slot++)
        {
            skillActions[slot] = playerActionMap.FindAction($"Skill {slot + 1}", false);
            if (skillActions[slot] != null)
            {
                skillActions[slot].started += HandleSkillStarted;
            }

            itemActions[slot] = playerActionMap.FindAction($"Item {slot + 1}", false);
            if (itemActions[slot] != null)
                itemActions[slot].performed += HandleItemPerformed;
        }

        UpdateBindingGroupForConnectedDevices();
        ApplyKeybindOverrides();

        playerActionMap.Enable();
        if (!gameplayInputEnabled)
            playerActionMap.Disable();
    }

    public void SetGameplayInputEnabled(bool enabled)
    {
        if (gameplayInputEnabled == enabled) return;

        gameplayInputEnabled = enabled;
        if (!enabled)
        {
            playerEntity?.CancelAttack();
            hasTarget = false;
        }

        if (playerActionMap == null || !isActiveAndEnabled) return;

        if (enabled)
            playerActionMap.Enable();
        else
            playerActionMap.Disable();
    }

    private void HandleDeviceChange(InputDevice device, InputDeviceChange change)
    {
        if (device is Gamepad)
        {
            if (change == InputDeviceChange.Added ||
                change == InputDeviceChange.Reconnected)
            {
                SetCurrentController(device);
                return;
            }

            if (change == InputDeviceChange.Removed ||
                change == InputDeviceChange.Disconnected ||
                change == InputDeviceChange.Disabled)
            {
                UpdateBindingGroupForConnectedDevices(device);
                return;
            }

            UpdateBindingGroupForConnectedDevices();
            return;
        }

        if (device is Keyboard)
        {
            if (change == InputDeviceChange.Added ||
                change == InputDeviceChange.Reconnected)
            {
                if (currentController is not Gamepad)
                    SetCurrentController(device);
                return;
            }

            if (change == InputDeviceChange.Removed ||
                change == InputDeviceChange.Disconnected ||
                change == InputDeviceChange.Disabled)
            {
                UpdateBindingGroupForConnectedDevices(device);
            }
        }
    }

    private void UpdateBindingGroupForConnectedDevices(InputDevice unavailableDevice = null)
    {
        if (currentController != null &&
            currentController != unavailableDevice &&
            currentController.added &&
            currentController.enabled)
        {
            SetCurrentController(currentController);
            return;
        }

        foreach (var gamepad in Gamepad.all)
        {
            if (gamepad != unavailableDevice && gamepad.added && gamepad.enabled)
            {
                SetCurrentController(gamepad);
                return;
            }
        }

        if (Keyboard.current != null &&
            Keyboard.current != unavailableDevice &&
            Keyboard.current.added &&
            Keyboard.current.enabled)
        {
            SetCurrentController(Keyboard.current);
        }
    }

    private void SelectInitialController()
    {
        if (Gamepad.current != null)
            SetCurrentController(Gamepad.current);
        else if (Keyboard.current != null)
            SetCurrentController(Keyboard.current);
    }

    private void HandleInputEvent(InputEventPtr eventPtr, InputDevice device)
    {
        if (device is not Gamepad && device is not Keyboard)
            return;

        if (eventPtr.type != StateEvent.Type &&
            eventPtr.type != DeltaStateEvent.Type)
        {
            return;
        }

        float inputThreshold = Mathf.Min(
            InputSystem.settings.defaultButtonPressPoint,
            Mathf.Max(0.01f, movementDeadzone));

        foreach (var control in eventPtr.EnumerateChangedControls(
                     device,
                     inputThreshold))
        {
            if (control != null)
            {
                SetCurrentController(device);
                break;
            }
        }
    }

    private void SetCurrentController(InputDevice device)
    {
        if (device == null) return;

        string bindingGroup = device is Gamepad
            ? controllerBindingGroup
            : keyboardBindingGroup;

        if (currentController == device && activeBindingGroup == bindingGroup)
            return;

        currentController = device;
        SetBindingGroup(bindingGroup);
    }

    private void SetBindingGroup(string bindingGroup)
    {
        if (runtimeInputActions == null || playerActionMap == null || activeBindingGroup == bindingGroup)
            return;

        bool mapWasEnabled = playerActionMap.enabled;
        if (mapWasEnabled)
            playerActionMap.Disable();

        runtimeInputActions.bindingMask = InputBinding.MaskByGroup(bindingGroup);
        activeBindingGroup = bindingGroup;

        if (mapWasEnabled)
            playerActionMap.Enable();

        Debug.Log($"[PlayerController] Input scheme aktif: {bindingGroup}", this);
    }

    public string GetInteractDisplayName()
    {
        return interactAction != null ? interactAction.GetBindingDisplayString() : interact.ToString();
    }

    public string GetInteractBindingPath()
    {
        return GetBindingPath(interactAction);
    }

    private string GetBindingPath(InputAction action)
    {
        if (action == null)
            return string.Empty;

        foreach (InputBinding binding in action.bindings)
        {
            if (binding.isComposite || binding.isPartOfComposite)
                continue;

            string path = binding.effectivePath;
            if (string.IsNullOrEmpty(path))
                continue;

            if (!string.IsNullOrEmpty(binding.groups))
            {
                bool groupMatches = false;
                foreach (string group in binding.groups.Split(';'))
                {
                    if (string.Equals(group, activeBindingGroup, StringComparison.OrdinalIgnoreCase))
                    {
                        groupMatches = true;
                        break;
                    }
                }

                if (!groupMatches)
                    continue;
                return path;
            }

            bool usesControllerPath =
                path.IndexOf("Gamepad", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("Joystick", StringComparison.OrdinalIgnoreCase) >= 0;
            bool usesKeyboardPath =
                path.IndexOf("Keyboard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("Mouse", StringComparison.OrdinalIgnoreCase) >= 0;
            if ((IsUsingController && usesControllerPath) || (!IsUsingController && usesKeyboardPath))
                return path;
        }

        return string.Empty;
    }

    public KeyCode GetInteractKeyCode()
    {
        return GetKeyCodeFromBindingPath(GetInteractBindingPath(), interact);
    }

    public KeyCode GetSkillKeyCode(int slot)
    {
        if (slot < 0 || slot >= SkillSlotCount)
            return KeyCode.None;

        InputAction skillAction = skillActions[slot];
        string bindingPath = GetBindingPath(skillAction);
        return GetKeyCodeFromBindingPath(bindingPath, GetSkillKey(slot));
    }

    public KeyCode GetItemKeyCode(int slot)
    {
        if (slot < 0 || slot >= SkillSlotCount)
            return KeyCode.None;

        string bindingPath = GetBindingPath(itemActions[slot]);
        return GetKeyCodeFromBindingPath(bindingPath, KeyCode.None);
    }

    private KeyCode GetKeyCodeFromBindingPath(string bindingPath, KeyCode keyboardFallback)
    {
        if (string.IsNullOrEmpty(bindingPath))
            return IsUsingController ? KeyCode.None : keyboardFallback;

        string controlName = bindingPath.Substring(bindingPath.LastIndexOf('/') + 1);
        if (IsUsingController)
            return GetControllerKeyCode(controlName);

        switch (controlName.ToLowerInvariant())
        {
            case "enter": return KeyCode.Return;
            case "numpadenter": return KeyCode.KeypadEnter;
            case "leftctrl": return KeyCode.LeftControl;
            case "rightctrl": return KeyCode.RightControl;
            case "leftalt": return KeyCode.LeftAlt;
            case "rightalt": return KeyCode.RightAlt;
        }

        if (controlName.StartsWith("digit", StringComparison.OrdinalIgnoreCase) &&
            controlName.Length == "digit".Length + 1)
            controlName = "Alpha" + controlName.Substring("digit".Length);
        else if (controlName.Length == 1 && char.IsDigit(controlName[0]))
            controlName = "Alpha" + controlName;

        return Enum.TryParse(controlName, true, out KeyCode keyCode) && keyCode != KeyCode.None
            ? keyCode
            : keyboardFallback;
    }

    private static KeyCode GetControllerKeyCode(string controlName)
    {
        for (int i = 0; i < ControllerControlNames.Length; i++)
        {
            if (string.Equals(controlName, ControllerControlNames[i], StringComparison.OrdinalIgnoreCase))
                return (KeyCode)((int)KeyCode.JoystickButton0 + i);
        }

        return KeyCode.None;
    }

    public string GetSkillDisplayName(int slot)
    {
        if (slot < 0 || slot >= SkillSlotCount) return string.Empty;
        return skillActions[slot] != null ? skillActions[slot].GetBindingDisplayString() : GetSkillKey(slot).ToString();
    }

    public string GetItemDisplayName(int slot)
    {
        if (slot < 0 || slot >= SkillSlotCount) return string.Empty;
        return itemActions[slot] != null ? itemActions[slot].GetBindingDisplayString() : $"Item {slot + 1}";
    }

    public void Setup()
    {
        var _currentPlayer = GameManager.Instance?.levelSpawnerManager.GetCurrentPlayer();
        if (_currentPlayer == null)
        {
            Debug.LogError("PlayerController: current player tidak ditemukan.");
            return;
        }

        playerEntity = _currentPlayer;
        // GameObject bukan Component, jadi GetComponent<GameObject>() selalu null.
        playerObject = _currentPlayer.gameObject;
        playerRb = _currentPlayer.GetComponent<Rigidbody>();
        facingDirection = playerObject.transform.localScale.x < 0f == negativeScaleFacesRight ? 1f : -1f;

        if (attackPoint == null)
        {
            attackPoint = playerObject.transform.Find("AttackPoint");
            if (attackPoint == null)
                attackPoint = playerObject.transform.Find("attackpoint");

            if (attackPoint == null)
            {
                Debug.LogWarning("[PlayerController] Child AttackPoint TIDAK DITEMUKAN di Player! Skill akan keluar dari pivot kaki.");
                attackPoint = playerObject.transform;
            }
            else
            {
                Debug.Log($"[PlayerController] Berhasil mengaitkan AttackPoint di posisi Y: {attackPoint.localPosition.y}");
            }

        }
    }

    // Cari IInteractable terdekat dalam interactRange, lalu panggil Interact()-nya.
    private void TryInteract()
    {
        Vector3 playerPos = playerRb.position;

        int count = Physics.OverlapSphereNonAlloc(
            playerPos, interactRange, interactBuffer, interactLayers,
            QueryTriggerInteraction.Collide);

        IInteractable nearest = null;
        float nearestSqrDist = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            var interactable = interactBuffer[i].GetComponentInParent<IInteractable>();
            if (interactable == null) continue;

            // Jarak ke titik terdekat collider (bukan ke pivot), supaya bangunan lebar tetap akurat.
            Vector3 closest = interactBuffer[i].bounds.ClosestPoint(playerPos);
            float sqrDist = ((Vector2)closest - (Vector2)playerPos).sqrMagnitude;

            if (sqrDist < nearestSqrDist)
            {
                nearestSqrDist = sqrDist;
                nearest = interactable;
            }
        }

        nearest?.Interact(playerEntity);
    }

    private void HandleInteract(InputAction.CallbackContext context)
    {
        if (playerEntity != null && playerEntity.CanAct)
            TryInteract();
    }

    private void HandleCancel(InputAction.CallbackContext context)
    {
        Stop();
        playerEntity?.CancelAttack();
    }

    private void HandleSkillStarted(InputAction.CallbackContext context)
    {
        if (playerEntity == null || !playerEntity.CanAct || !IsNightCombatActive()) return;

        int slot = GetActionSlot(context.action.name, "Skill ");
        if (slot < 0 || slot >= SkillSlotCount) return;
        QueueSkillForAttack(slot, GetFacingAimDirection());
    }

    private void HandleItemPerformed(InputAction.CallbackContext context)
    {
        if (playerEntity == null || !playerEntity.CanAct) return;

        int slot = GetActionSlot(context.action.name, "Item ");
        if (slot < 0 || slot >= SkillSlotCount) return;

        GameManager.Instance?.itemManager?.UseItem(slot, playerEntity);
    }

    private static int GetActionSlot(string actionName, string prefix)
    {
        if (!actionName.StartsWith(prefix) || !int.TryParse(actionName.Substring(prefix.Length), out int oneBasedSlot))
            return -1;

        return oneBasedSlot - 1;
    }

    private Vector2 GetFacingAimDirection()
    {
        return facingDirection >= 0f ? Vector2.right : Vector2.left;
    }

    private void SetFacingDirection(float directionX)
    {
        if (Mathf.Abs(directionX) <= movementDeadzone) return;

        facingDirection = Mathf.Sign(directionX);
        if (playerObject == null) return;

        Vector3 scale = playerObject.transform.localScale;
        bool shouldBeNegative = (facingDirection > 0f) == negativeScaleFacesRight;
        scale.x = Mathf.Abs(scale.x) * (shouldBeNegative ? -1f : 1f);
        playerObject.transform.localScale = scale;
    }

    private void QueueSkillForAttack(int slot, Vector2 direction)
    {
        if (playerEntity == null || !playerEntity.CanAct) return;
        playerEntity.RequestAttack(slot, attackPoint, direction);
    }

    /// <summary>Membatalkan serangan yang menunggu animation event.</summary>
    public void CancelSkillCast()
    {
        Stop();
        playerEntity?.CancelAttack();
    }

    private static bool IsNightCombatActive()
    {
        var gameManager = GameManager.Instance;
        return gameManager != null && gameManager.gameState == GameState.Combat && !gameManager.IsTransitioning;
    }

    #region Keybind

    private void ApplyKeybindOverrides()
    {
        if (runtimeInputActions == null) return;

        var mapWasEnabled = playerActionMap != null && playerActionMap.enabled;
        if (mapWasEnabled)
            playerActionMap.Disable();

        foreach (var map in runtimeInputActions.actionMaps)
        {
            foreach (var action in map.actions)
                action.RemoveAllBindingOverrides();
        }

        CopyOverridesFrom(inputActions);

        var applied = 0;
        if (KeybindManager.Instance != null)
        {
            foreach (var kvp in KeybindManager.Instance.GetAllOverrides())
            {
                if (!TryParseOverrideKey(kvp.Key, out var actionName, out var partName, out var schemeName))
                    continue;
                if (string.IsNullOrEmpty(kvp.Value)) continue;

                var action = runtimeInputActions.FindAction(actionName, false);
                if (action == null) continue;

                var bindingIndex = FindOverrideBindingIndex(action, schemeName, partName);
                if (bindingIndex < 0) continue;

                action.ApplyBindingOverride(bindingIndex, kvp.Value);
                applied++;
            }
        }

        if (mapWasEnabled)
            playerActionMap.Enable();

        Debug.Log($"[PlayerController] Keybind override aktif: {applied}", this);
    }

    private void CopyOverridesFrom(InputActionAsset source)
    {
        if (source == null || source == runtimeInputActions) return;

        foreach (var sourceMap in source.actionMaps)
        {
            var destMap = runtimeInputActions.FindActionMap(sourceMap.name, false);
            if (destMap == null) continue;

            foreach (var sourceAction in sourceMap.actions)
            {
                var destAction = destMap.FindAction(sourceAction.name, false);
                if (destAction == null) continue;

                var count = Mathf.Min(sourceAction.bindings.Count, destAction.bindings.Count);
                for (var i = 0; i < count; i++)
                {
                    var overridePath = sourceAction.bindings[i].overridePath;
                    if (string.IsNullOrEmpty(overridePath)) continue;
                    destAction.ApplyBindingOverride(i, overridePath);
                }
            }
        }
    }

    private static bool TryParseOverrideKey(string key, out string actionName, out string partName, out string schemeName)
    {
        actionName = null;
        partName = null;
        schemeName = null;
        if (string.IsNullOrEmpty(key)) return false;

        var schemeSplit = key.LastIndexOf('_');
        if (schemeSplit <= 0 || schemeSplit >= key.Length - 1) return false;

        schemeName = key.Substring(schemeSplit + 1);
        var body = key.Substring(0, schemeSplit);
        var partSplit = body.IndexOf('|');
        if (partSplit >= 0)
        {
            actionName = body.Substring(0, partSplit);
            partName = body.Substring(partSplit + 1);
        }
        else
        {
            actionName = body;
        }

        return !string.IsNullOrEmpty(actionName);
    }

    private int FindOverrideBindingIndex(InputAction action, string schemeName, string partName)
    {
        for (int i = 0; i < action.bindings.Count; i++)
        {
            var binding = action.bindings[i];
            if (binding.isComposite) continue;

            if (string.IsNullOrEmpty(partName))
            {
                if (binding.isPartOfComposite) continue;
            }
            else if (!binding.isPartOfComposite || binding.name != partName)
            {
                continue;
            }

            if (BindingMatchesScheme(action, i, schemeName))
                return i;
        }

        return -1;
    }

    private bool BindingMatchesScheme(InputAction action, int bindingIndex, string schemeName)
    {
        var groups = action.bindings[bindingIndex].groups;
        if (string.IsNullOrEmpty(groups))
        {
            for (int i = bindingIndex; i >= 0; i--)
            {
                if (!action.bindings[i].isComposite) continue;
                groups = action.bindings[i].groups;
                break;
            }
        }

        if (string.IsNullOrEmpty(groups)) return false;
        if (groups.Contains(schemeName)) return true;
        if (schemeName == controllerBindingGroup && groups.Contains("Gamepad")) return true;
        if (schemeName == keyboardBindingGroup && groups.Contains("Keyboard")) return true;
        return false;
    }

    #endregion

    private KeyCode GetSkillKey(int slot)
    {
        switch (slot)
        {
            case 0: return skill1;
            case 1: return skill2;
            case 2: return skill3;
            default: return skill4;
        }
    }

    private void FixedUpdate()
    {
        if (playerRb == null || playerEntity == null) return;

        if (playerEntity.IsKnockedBack) // knockback
        {
            hasTarget = false;
            return;
        }

        Vector3 vel = playerRb.linearVelocity; // Unity 6. Di versi lama pakai .velocity

        if (!playerEntity.CanAct)
        {
            hasTarget = false;
            vel.x = 0f;
            playerRb.linearVelocity = vel;
            return;
        }

        if (playerEntity.IsAttackDashing)
            return;

        Vector2 movement = moveAction != null
                    ? moveAction.ReadValue<Vector2>()
                    : Vector2.zero;

        if (Mathf.Abs(movement.x) > movementDeadzone)
        {
            hasTarget = false;
            SetFacingDirection(movement.x);
            vel.x = movement.x * playerEntity.MoveSpeed;
            playerRb.linearVelocity = vel;
            return;
        }

        // Dash-on-attack: melesat cepat ke musuh sementara animasi attack berjalan.
        // bool dashing = weaponSkillController != null && weaponSkillController.IsApproachingEnemy;
        // if (wasDashingToEnemy && !dashing)
        // {
        //     wasDashingToEnemy = false;
        //     Stop();
        //     return;
        // }
        // wasDashingToEnemy = dashing;

        // if (dashing)
        // {
        //     hasTarget = false; // dash pakai target sendiri, jangan pakai movement state biasa
        //     targetX = weaponSkillController.ApproachTargetX;
        // }

        // Vector2 movement = dashing || moveAction == null
        //     ? Vector2.zero
        //     : moveAction.ReadValue<Vector2>();
        // if (Mathf.Abs(movement.x) > movementDeadzone)
        // {
        //     if (dashing) weaponSkillController.StopApproachDash();
        //     hasTarget = false;
        //     SetFacingDirection(movement.x);
        //     vel.x = movement.x * playerEntity.MoveSpeed;
        //     playerRb.linearVelocity = vel;
        //     return;
        // }

        // if (dashing)
        // {
        //     float deltaDash = targetX - playerRb.position.x;
        //     float arrival = Mathf.Max(stopDistance, 0.05f);
        //     float dashSpeed = weaponSkillController.ApproachDashSpeed;
        //     float step = dashSpeed * Time.fixedDeltaTime;

        //     // Snap ke target jika sudah dekat / satu langkah lagi akan melewati target.
        //     // Ini mencegah overshoot bolak-balik (flicker facing kanan-kiri).
        //     if (Mathf.Abs(deltaDash) <= arrival || step >= Mathf.Abs(deltaDash))
        //     {
        //         Vector3 snapPos = playerRb.position;
        //         snapPos.x = targetX;
        //         playerRb.position = snapPos;
        //         vel.x = 0f;
        //         playerRb.linearVelocity = vel;
        //         weaponSkillController.StopApproachDash();
        //         wasDashingToEnemy = false;
        //         return;
        //     }

        //     SetFacingDirection(deltaDash);
        //     vel.x = Mathf.Sign(deltaDash) * dashSpeed;
        //     playerRb.linearVelocity = vel;
        //     return;
        // }

        if (!hasTarget)
        {
            vel.x = 0f;
            playerRb.linearVelocity = vel;
            return;
        }

        float delta = targetX - playerRb.position.x;

        if (Mathf.Abs(delta) <= stopDistance)
        {
            hasTarget = false;
            vel.x = 0f;
        }
        else
        {
            SetFacingDirection(delta);
            var moveSpeed = playerEntity.MoveSpeed;
            vel.x = Mathf.Sign(delta) * moveSpeed;
        }

        // Y tetap dibiarkan supaya gravitasi dan lompat tidak terganggu.
        playerRb.linearVelocity = vel;
    }

    // Hentikan pergerakan seketika: hapus target dan nolkan kecepatan horizontal sekarang juga.
    public void Stop()
    {
        hasTarget = false;
        if (playerRb != null)
        {
            Vector3 vel = playerRb.linearVelocity;
            vel.x = 0f;
            playerRb.linearVelocity = vel;
        }
    }

    public void MoveTo(float worldX)
    {
        targetX = worldX;
        hasTarget = true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Vector3 pos = playerRb != null ? playerRb.position : transform.position;
        Gizmos.DrawWireSphere(pos, interactRange);
    }
}
