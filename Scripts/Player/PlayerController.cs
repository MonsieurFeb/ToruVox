using System;
using System.Collections.Generic;
using Godot;

namespace ToruVox
{
    public partial class PlayerController : Node3D
    {
        // Events
        public event Action<float> OnMiningProgressChanged;
        public event Action<string> OnInteractHintChanged;
        public event Action<bool> OnRequestOpenModal;
        public event Action<List<Vector2I>> OnChunksModified;

        // State & Properties
        public float Yaw { get; set; }
        public float Pitch { get; set; }
        public bool IsPlaying { get; set; }
        public bool IsModalOpen { get; set; }
        public bool IsMiningActive { get; set; }

        // Virtual input flags for mobile HUD buttons
        public bool MoveForward { get; set; }
        public bool MoveBackward { get; set; }
        public bool MoveLeft { get; set; }
        public bool MoveRight { get; set; }
        public bool JumpPressed { get; set; }

        private Camera3D _camera;
        private Node3D _handGroup;
        private MeshInstance3D _handSprite;
        private MeshInstance3D _handDefault;
        private VoxelWorldData _worldData;
        private InventorySystem _inventory;
        private ImageTexture _atlasTexture;

        private readonly PlayerMovementMotor _motor = new();
        private readonly PlayerBlockInteractor _interactor = new();

        private float _swingTime;
        private string _lastHint = "";
        private readonly Vector3 _cameraOffset = Vector3.Zero;

        public override void _Ready()
        {
            _camera = new Camera3D { Fov = 75f, Near = 0.1f, Far = 100f, Current = true };
            AddChild(_camera);
            _camera.Rotation = new Vector3(Pitch, Yaw, 0f);
        }

        public void Initialize(VoxelWorldData worldData, InventorySystem inventory, ImageTexture atlasTexture)
        {
            _worldData = worldData;
            _inventory = inventory;
            _atlasTexture = atlasTexture;

            BuildHandNodes();

            _motor.Initialize(this, _worldData);
            _interactor.Initialize(this, _camera, _worldData, _inventory, _cameraOffset);

            _interactor.OnMiningProgressChanged += progress => OnMiningProgressChanged?.Invoke(progress);
            _interactor.OnRequestOpenModal += isFurnace => OnRequestOpenModal?.Invoke(isFurnace);
            _interactor.OnChunksModified += chunks => OnChunksModified?.Invoke(chunks);

            _inventory.OnInventoryChanged += UpdateHeldItemModel;
            _inventory.OnSelectedSlotChanged += _ => UpdateHeldItemModel();
            UpdateHeldItemModel();
        }

        private void BuildHandNodes()
        {
            _handGroup = new Node3D
            {
                Position = new Vector3(0.42f, -0.34f, -0.58f),
                Rotation = new Vector3(0.2f, -0.5f, 0.15f)
            };
            _camera.AddChild(_handGroup);

            _handSprite = new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = new Vector2(0.34f, 0.34f) },
                Position = new Vector3(-0.02f, 0.06f, 0.04f),
                Rotation = new Vector3(-0.1f, 0.35f, 0.1f),
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoTexture = _atlasTexture,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                    AlphaScissorThreshold = 0.1f,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest
                }
            };
            _handGroup.AddChild(_handSprite);

            _handDefault = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.14f, 0.14f, 0.36f) },
                Position = new Vector3(0.04f, -0.04f, 0.08f),
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.941f, 0.698f, 0.518f),
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                }
            };
            _handGroup.AddChild(_handDefault);
        }

        public void SetPositionAndRotation(Vector3 pos, float yaw, float pitch)
        {
            GlobalPosition = pos;
            _motor.ResetVelocity();
            Yaw = yaw;
            Pitch = pitch;
            if (_camera != null)
                _camera.Rotation = new Vector3(pitch, yaw, 0f);
        }

        public void SetMouseCaptured(bool captured)
        {
            if (OS.GetName() != "Android")
            {
                Input.MouseMode = captured ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
            }
        }

        public void TriggerPrimaryActionDown() => IsMiningActive = true;

        public void TriggerPrimaryActionUp()
        {
            IsMiningActive = false;
            _interactor.ResetMiningState();
        }

        public void TriggerSecondaryAction() => _interactor.TriggerSecondaryAction();

        public override void _UnhandledInput(InputEvent @event)
        {
            if (!IsPlaying || IsModalOpen) return;

            if (@event is InputEventMouseMotion mouseMotion && Input.MouseMode == Input.MouseModeEnum.Captured)
            {
                Yaw -= mouseMotion.Relative.X * 0.0025f;
                Pitch = Mathf.Clamp(Pitch - mouseMotion.Relative.Y * 0.0025f, -1.56f, 1.56f);
                _camera.Rotation = new Vector3(Pitch, Yaw, 0f);
            }
            else if (@event is InputEventScreenDrag screenDrag)
            {
                Yaw -= screenDrag.Relative.X * 0.005f;
                Pitch = Mathf.Clamp(Pitch - screenDrag.Relative.Y * 0.005f, -1.56f, 1.56f);
                _camera.Rotation = new Vector3(Pitch, Yaw, 0f);
            }
            else if (@event is InputEventMouseButton mouseBtn)
            {
                HandleMouseButton(mouseBtn);
            }
            else if (@event is InputEventKey keyEvent && !keyEvent.Echo)
            {
                HandleKeyEvent(keyEvent);
            }
        }

        private void HandleMouseButton(InputEventMouseButton mouseBtn)
        {
            if (mouseBtn.ButtonIndex == MouseButton.Left)
            {
                if (mouseBtn.Pressed)
                {
                    if (OS.GetName() != "Android" && Input.MouseMode != Input.MouseModeEnum.Captured)
                        SetMouseCaptured(true);
                    TriggerPrimaryActionDown();
                }
                else
                {
                    TriggerPrimaryActionUp();
                }
            }
            else if (mouseBtn.ButtonIndex == MouseButton.Right && mouseBtn.Pressed)
            {
                TriggerSecondaryAction();
            }
            else if (mouseBtn.ButtonIndex == MouseButton.WheelDown && mouseBtn.Pressed)
            {
                _inventory.SelectSlot((_inventory.SelectedSlotIndex + 1) % InventorySystem.HotbarSize);
            }
            else if (mouseBtn.ButtonIndex == MouseButton.WheelUp && mouseBtn.Pressed)
            {
                _inventory.SelectSlot((_inventory.SelectedSlotIndex - 1 + InventorySystem.HotbarSize) % InventorySystem.HotbarSize);
            }
        }

        private void HandleKeyEvent(InputEventKey keyEvent)
        {
            bool pressed = keyEvent.Pressed;
            switch (keyEvent.Keycode)
            {
                case Key.W:
                case Key.Up:
                    MoveForward = pressed;
                    break;
                case Key.S:
                case Key.Down:
                    MoveBackward = pressed;
                    break;
                case Key.A:
                case Key.Left:
                    MoveLeft = pressed;
                    break;
                case Key.D:
                case Key.Right:
                    MoveRight = pressed;
                    break;
                case Key.Space:
                    JumpPressed = pressed;
                    break;
                case Key.E when pressed:
                    TriggerPrimaryActionUp();
                    OnRequestOpenModal?.Invoke(false);
                    GetViewport().SetInputAsHandled();
                    break;
                case >= Key.Key1 and <= Key.Key7 when pressed:
                    _inventory.SelectSlot((int)(keyEvent.Keycode - Key.Key1));
                    break;
            }
        }

        public override void _Process(double delta)
        {
            float dt = Mathf.Min((float)delta, 0.1f);
            UpdateHandAnimation(dt);

            if (!IsPlaying || IsModalOpen)
            {
                UpdateHint("");
                _interactor.ResetMiningState();
                return;
            }

            _motor.UpdateMovement(dt);
            string hint = _interactor.UpdateTargetAndMining(dt, IsMiningActive);
            UpdateHint(hint);
        }

        private void UpdateHint(string hint)
        {
            if (_lastHint != hint)
            {
                _lastHint = hint;
                OnInteractHintChanged?.Invoke(hint);
            }
        }

        private void UpdateHandAnimation(float delta)
        {
            if (_handGroup == null) return;

            if (IsMiningActive)
            {
                _swingTime += delta * 14f;
                float s = Mathf.Sin(_swingTime);
                _handGroup.Rotation = new Vector3(
                    0.2f - Mathf.Abs(s) * 0.85f,
                    _handGroup.Rotation.Y,
                    0.15f + s * 0.25f
                );
            }
            else
            {
                _swingTime = 0f;
                float k = Mathf.Min(1f, delta * 15f);
                _handGroup.Rotation = new Vector3(
                    _handGroup.Rotation.X + (0.2f - _handGroup.Rotation.X) * k,
                    _handGroup.Rotation.Y,
                    _handGroup.Rotation.Z + (0.15f - _handGroup.Rotation.Z) * k
                );
            }
        }

        private void UpdateHeldItemModel()
        {
            if (_handGroup == null || _inventory == null) return;

            var stack = _inventory.HotbarSlots[_inventory.SelectedSlotIndex];
            ItemDef itemDef = default;
            bool hasItem = stack != null && stack.Count > 0 && ItemRegistry.Items.TryGetValue(stack.Id, out itemDef);

            _handSprite.Visible = hasItem;
            _handDefault.Visible = !hasItem;

            if (hasItem)
            {
                int tileIndex = itemDef.TileIndex;
                int col = tileIndex % 7;
                int row = tileIndex / 7;

                var mat = (_handSprite.MaterialOverride ?? (_handSprite.Mesh as QuadMesh)?.Material) as StandardMaterial3D;
                if (mat != null)
                {
                    mat.Uv1Scale = new Vector3(1f / 7f, 1f / 6f, 1f);
                    mat.Uv1Offset = new Vector3(col / 7f, row / 6f, 0f);
                }
            }
        }
    }
}
