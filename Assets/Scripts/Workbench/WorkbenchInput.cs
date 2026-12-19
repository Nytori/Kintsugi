using System;
using UnityEngine;
using UnityEngine.InputSystem;

internal sealed class WorkbenchInput : IDisposable
{
    private readonly InputActionMap map;
    private readonly InputAction move;
    private readonly InputAction lift;
    private readonly InputAction turn;
    private readonly InputAction roll;
    private readonly InputAction fineControl;
    private readonly InputAction drop;
    private readonly InputAction pointerPosition;
    private readonly InputAction select;
    private readonly InputAction rightDrag;
    private readonly InputAction cameraDrag;
    private readonly InputAction focusToggle;
    private readonly InputAction look;

    public bool HasPointer => pointerPosition.controls.Count > 0;
    public Vector2 PointerPosition => pointerPosition.ReadValue<Vector2>();
    public bool SelectPressed => select.WasPressedThisFrame();
    public bool SelectHeld => select.IsPressed();
    public bool RightDragHeld => rightDrag.IsPressed();
    public bool CameraDragHeld => cameraDrag.IsPressed();
    public bool DropPressed => drop.WasPressedThisFrame();
    public bool FineControlHeld => fineControl.IsPressed();
    public bool FocusTogglePressed => focusToggle.WasPressedThisFrame();
    public Vector2 LookDelta => look.ReadValue<Vector2>();

    public Vector3 Movement
    {
        get
        {
            Vector2 planar = move.ReadValue<Vector2>();
            return new Vector3(planar.x, lift.ReadValue<float>(), planar.y);
        }
    }

    public Vector3 Rotation
    {
        get
        {
            Vector2 pitchYaw = turn.ReadValue<Vector2>();
            return new Vector3(pitchYaw.y, pitchYaw.x, roll.ReadValue<float>());
        }
    }

    public WorkbenchInput(InputActionAsset asset, bool allowFreeLook)
    {
        InputActionMap sharedMap = asset.FindActionMap("Workbench")
            ?? throw new ArgumentException("The input asset must contain a Workbench action map.", nameof(asset));
        map = allowFreeLook ? sharedMap.Clone() : sharedMap;
        move = map.FindAction("Move", true);
        lift = map.FindAction("Lift", true);
        turn = map.FindAction("Turn", true);
        roll = map.FindAction("Roll", true);
        fineControl = map.FindAction("FineControl", true);
        drop = map.FindAction("Drop", true);
        pointerPosition = map.FindAction("PointerPosition", true);
        select = map.FindAction("Select", true);
        rightDrag = map.FindAction("RightDrag", true);
        cameraDrag = map.FindAction("CameraDrag", true);

        if (allowFreeLook)
        {
            focusToggle = map.FindAction("FocusToggle", true);
            look = map.FindAction("Look", true);
            lift.ApplyBindingOverride("<Keyboard>/c", path: "<Keyboard>/e");
        }
    }

    public void Enable() => map.Enable();
    public void Disable() => map.Disable();

    public void Dispose()
    {
        if (map.asset == null)
            map.Dispose();
    }
}
