using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ZombieDice
{
    /// <summary>
    /// New Input System 입력을 코드로 정의 (.inputactions 에셋 없이 바로 동작).
    /// 다른 컴포넌트는 이 클래스의 이벤트/프로퍼티만 읽는다.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class PlayerInputHandler : MonoBehaviour
    {
        private InputAction move, look, jump, sprint, attack, interact, reload;
        private InputAction inventory, map, flashlight, drop, navUp, navDown, scroll;
        private InputAction crouch, journal, craft, statsMenu;
        private InputAction[] hotbar;
        private InputAction[] all;

        // 연속 입력값
        public Vector2 Move => move.ReadValue<Vector2>();
        public Vector2 Look => look.ReadValue<Vector2>();
        public bool SprintHeld => sprint.IsPressed();
        public bool AttackHeld => attack.IsPressed();

        // 단발 입력 이벤트
        public event Action JumpPressed;
        public event Action AttackPressed;
        public event Action InteractPressed;
        public event Action ReloadPressed;
        public event Action InventoryToggled;
        public event Action MapToggled;
        public event Action FlashlightToggled;
        public event Action DropPressed;
        public event Action CrouchToggled;     // C
        public event Action JournalToggled;    // J
        public event Action CraftPressed;      // B
        public event Action StatsMenuPressed;  // P
        public event Action<int> HotbarPressed;   // 0~3 (키 1~4)
        public event Action<int> NavigatePressed; // -1 위, +1 아래

        private void Awake()
        {
            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            move.AddBinding("<Gamepad>/leftStick");

            look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");

            jump = Button("Jump", "<Keyboard>/space");
            sprint = Button("Sprint", "<Keyboard>/leftShift");
            attack = Button("Attack", "<Mouse>/leftButton");
            interact = Button("Interact", "<Keyboard>/e");
            reload = Button("Reload", "<Keyboard>/r");
            inventory = Button("Inventory", "<Keyboard>/tab");
            map = Button("Map", "<Keyboard>/m");
            flashlight = Button("Flashlight", "<Keyboard>/f");
            drop = Button("Drop", "<Keyboard>/x");
            navUp = Button("NavUp", "<Keyboard>/upArrow");
            navDown = Button("NavDown", "<Keyboard>/downArrow");
            scroll = new InputAction("Scroll", InputActionType.Value, "<Mouse>/scroll/y");
            crouch = Button("Crouch", "<Keyboard>/c");
            journal = Button("Journal", "<Keyboard>/j");
            craft = Button("Craft", "<Keyboard>/b");
            statsMenu = Button("Stats", "<Keyboard>/p");

            hotbar = new InputAction[4];
            for (int i = 0; i < hotbar.Length; i++)
            {
                int index = i; // 클로저 캡처용 복사
                hotbar[i] = Button($"Hotbar{i + 1}", $"<Keyboard>/{i + 1}");
                hotbar[i].performed += _ => HotbarPressed?.Invoke(index);
            }

            jump.performed += _ => JumpPressed?.Invoke();
            attack.performed += _ => AttackPressed?.Invoke();
            interact.performed += _ => InteractPressed?.Invoke();
            reload.performed += _ => ReloadPressed?.Invoke();
            inventory.performed += _ => InventoryToggled?.Invoke();
            map.performed += _ => MapToggled?.Invoke();
            flashlight.performed += _ => FlashlightToggled?.Invoke();
            drop.performed += _ => DropPressed?.Invoke();
            crouch.performed += _ => CrouchToggled?.Invoke();
            journal.performed += _ => JournalToggled?.Invoke();
            craft.performed += _ => CraftPressed?.Invoke();
            statsMenu.performed += _ => StatsMenuPressed?.Invoke();
            navUp.performed += _ => NavigatePressed?.Invoke(-1);
            navDown.performed += _ => NavigatePressed?.Invoke(1);
            scroll.performed += ctx =>
            {
                float y = ctx.ReadValue<float>();
                if (Mathf.Abs(y) > 0.01f) NavigatePressed?.Invoke(y > 0f ? -1 : 1);
            };

            all = new[] { move, look, jump, sprint, attack, interact, reload, inventory, map, flashlight, drop, navUp, navDown, scroll,
                          crouch, journal, craft, statsMenu };
        }

        private static InputAction Button(string name, string binding)
        {
            return new InputAction(name, InputActionType.Button, binding);
        }

        private void OnEnable()
        {
            foreach (var a in all) a.Enable();
            foreach (var a in hotbar) a.Enable();
        }

        private void OnDisable()
        {
            foreach (var a in all) a.Disable();
            foreach (var a in hotbar) a.Disable();
        }

        private void OnDestroy()
        {
            foreach (var a in all) a.Dispose();
            foreach (var a in hotbar) a.Dispose();
        }
    }
}
