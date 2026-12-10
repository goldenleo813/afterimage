using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterimage
{
    // Turns the project-wide Input System actions into one DuelistInput per simulation tick.
    // Aim comes from the mouse pointer (relative to the knight on screen) or the right stick,
    // whichever was used last. Dash is a press latched until a tick consumes it.
    public class PlayerInputBridge : MonoBehaviour
    {
        public MatchDirector director;
        public Camera worldCamera;

        InputAction move, aim, point, fire, dash, pause;
        bool dashLatched;
        bool stickAiming;
        Vector2 lastStick = Vector2.right;
        Vector2 lastPointer;

        void OnEnable()
        {
            var a = InputSystem.actions;
            move = a.FindAction("Player/Move", true);
            aim = a.FindAction("Player/Aim", true);
            point = a.FindAction("Player/Point", true);
            fire = a.FindAction("Player/Fire", true);
            dash = a.FindAction("Player/Dash", true);
            pause = a.FindAction("Player/Pause", true);
            dash.performed += OnDash;
            pause.performed += OnPause;
            a.FindActionMap("Player").Enable();
        }

        void OnDisable()
        {
            if (dash != null) dash.performed -= OnDash;
            if (pause != null) pause.performed -= OnPause;
        }

        void OnDash(InputAction.CallbackContext _) => dashLatched = true;
        void OnPause(InputAction.CallbackContext _) => director.TogglePause();

        void Update()
        {
            var stick = aim.ReadValue<Vector2>();
            if (stick.sqrMagnitude > 0.2f) { stickAiming = true; lastStick = stick; }
            var p = point.ReadValue<Vector2>();
            if ((p - lastPointer).sqrMagnitude > 4f) { stickAiming = false; lastPointer = p; }
        }

        // Test hook: automated play-throughs drive the player through this instead of devices.
        public System.Func<Vector2, DuelistInput> Override;

        public DuelistInput ReadTick(Vector2 selfPosition)
        {
            if (Override != null) return Override(selfPosition);
            var i = new DuelistInput
            {
                Move = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f),
                Fire = fire.IsPressed(),
                Dash = dashLatched,
                Aim = stickAiming ? lastStick : PointerAim(selfPosition),
            };
            dashLatched = false;
            return i;
        }

        Vector2 PointerAim(Vector2 selfPosition)
        {
            if (worldCamera == null) return Vector2.zero;
            var screen = point.ReadValue<Vector2>();
            var world = worldCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -worldCamera.transform.position.z));
            return (Vector2)world - selfPosition;
        }

        // World position of the reticle, for the crosshair view.
        public bool TryGetReticle(Vector2 selfPosition, out Vector2 world)
        {
            if (stickAiming) { world = selfPosition + lastStick.normalized * 3f; return true; }
            world = selfPosition + PointerAim(selfPosition);
            return worldCamera != null;
        }

        public bool UsingStick => stickAiming;
    }
}
