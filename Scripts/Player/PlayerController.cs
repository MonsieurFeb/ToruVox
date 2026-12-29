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

        // Private fields
        private Camera3D _camera;
        private Node3D _handGroup;
        private MeshInstance3D _handSprite;
        private MeshInstance3D _handDefault;
        private MeshInstance3D _highlightMesh;
        private MeshInstance3D _crackOverlayMesh;
        private VoxelWorldData _worldData;
        private InventorySystem _inventory;
        private ImageTexture _atlasTexture;
        private Vector3 _velocity;
        private bool _isJumping;
        private float _miningProgress;
        private Vector3I _miningTargetPos;
        private bool _hasMiningTarget;
        private float _swingTime;
        private string _lastHint = "";
        private readonly Vector3 _cameraOffset = new Vector3(0f, 0f, 0f);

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

            // Attach hand to camera so it moves with player view
            _handGroup = new Node3D
            {
                Position = new Vector3(0.42f, -0.34f, -0.58f),
                Rotation = new Vector3(0.2f, -0.5f, 0.15f)
            };
            _camera.AddChild(_handGroup);

            // Held item sprite
            _handSprite = new MeshInstance3D();
            var quadMesh = new QuadMesh { Size = new Vector2(0.34f, 0.34f) };
            _handSprite.Mesh = quadMesh;
            _handSprite.Position = new Vector3(-0.02f, 0.06f, 0.04f);
            _handSprite.Rotation = new Vector3(-0.1f, 0.35f, 0.1f);

            var spriteMaterial = new StandardMaterial3D
            {
                AlbedoTexture = _atlasTexture,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.1f,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest
            };
            _handSprite.MaterialOverride = spriteMaterial;
            _handGroup.AddChild(_handSprite);

            // Default empty hand
            _handDefault = new MeshInstance3D();
            _handDefault.Mesh = new BoxMesh { Size = new Vector3(0.14f, 0.14f, 0.36f) };
            _handDefault.Position = new Vector3(0.04f, -0.04f, 0.08f);
            _handDefault.MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.941f, 0.698f, 0.518f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
            _handGroup.AddChild(_handDefault);

            // Wireframe block highlight (12 line edges)
            _highlightMesh = new MeshInstance3D
            {
                Mesh = CreateWireframeBoxMesh(1.006f),
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = Colors.Black,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                },
                TopLevel = true,
                Visible = false
            };
            AddChild(_highlightMesh);

            // Mining crack overlay
            _crackOverlayMesh = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(1.01f, 1.01f, 1.01f) },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.067f, 0.067f, 0.067f, 0f),
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha
                },
                TopLevel = true,
                Visible = false
            };
            AddChild(_crackOverlayMesh);

            _inventory.OnInventoryChanged += UpdateHeldItemModel;
            _inventory.OnSelectedSlotChanged += _ => UpdateHeldItemModel();
            UpdateHeldItemModel();
        }

        private static ImmediateMesh CreateWireframeBoxMesh(float size)
        {
            float h = size * 0.5f;
            var mesh = new ImmediateMesh();
            mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);

            Vector3[] p =
            {
                new Vector3(-h, -h, -h), new Vector3( h, -h, -h),
                new Vector3( h, -h,  h), new Vector3(-h, -h,  h),
                new Vector3(-h,  h, -h), new Vector3( h,  h, -h),
                new Vector3( h,  h,  h), new Vector3(-h,  h,  h)
            };

            int[] edges = { 0, 1, 1, 2, 2, 3, 3, 0, 4, 5, 5, 6, 6, 7, 7, 4, 0, 4, 1, 5, 2, 6, 3, 7 };
            for (int i = 0; i < edges.Length; i++)
            {
                mesh.SurfaceAddVertex(p[edges[i]]);
            }

            mesh.SurfaceEnd();
            return mesh;
        }

        public void SetPositionAndRotation(Vector3 pos, float yaw, float pitch)
        {
            GlobalPosition = pos;
            _velocity = Vector3.Zero;
            _isJumping = false;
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

        public void TriggerPrimaryActionDown()
        {
            IsMiningActive = true;
        }

        public void TriggerPrimaryActionUp()
        {
            IsMiningActive = false;
            ResetMiningState();
        }

        private void ResetMiningState()
        {
            _hasMiningTarget = false;
            _miningProgress = 0f;
            OnMiningProgressChanged?.Invoke(0f);
            if (_crackOverlayMesh != null)
                _crackOverlayMesh.Visible = false;
        }

        public void TriggerSecondaryAction()
        {
            if (_worldData == null || _inventory == null) return;

            Vector3 forwardDir = -_camera.GlobalTransform.Basis.Z;
            VoxelHit hit = _worldData.RaycastVoxel(GlobalPosition + _cameraOffset, forwardDir, 6.5f);
            if (!hit.IsHit) return;

            int blockId = ItemRegistry.BaseBlockId(hit.BlockId);
            if (blockId == 7 || blockId == 12)
            {
                OnRequestOpenModal?.Invoke(blockId == 12);
                return;
            }

            var selectedSlot = _inventory.HotbarSlots[_inventory.SelectedSlotIndex];
            if (selectedSlot == null || selectedSlot.Count <= 0) return;

            int itemId = selectedSlot.Id;
            if (!ItemRegistry.Items.TryGetValue(itemId, out var itemDef) || !itemDef.IsPlaceable)
                return;

            int nx = hit.BlockPos.X + hit.Normal.X;
            int ny = hit.BlockPos.Y + hit.Normal.Y;
            int nz = hit.BlockPos.Z + hit.Normal.Z;

            if (CheckPlayerOverlap(new Vector3(nx, ny, nz)))
                return;

            if (_inventory.ConsumeSlotItem(InventorySystem.SlotArea.Hotbar, _inventory.SelectedSlotIndex, 1))
            {
                int orient = 0;
                if (itemId == 4)
                {
                    orient = hit.Normal.X != 0 ? 1 : (hit.Normal.Z != 0 ? 2 : 0);
                }
                else if (itemId == 12)
                {
                    float dx = (nx + 0.5f) - GlobalPosition.X;
                    float dz = (nz + 0.5f) - GlobalPosition.Z;
                    orient = Math.Abs(dx) > Math.Abs(dz) ? (dx > 0 ? 1 : 0) : (dz > 0 ? 3 : 2);
                }

                byte voxelValue = ItemRegistry.PackVoxel(itemId, orient);
                var modifiedChunks = _worldData.SetVoxel(nx, ny, nz, voxelValue);
                _worldData.RemoveDirtGrow(new Vector3I(nx, ny - 1, nz));
                if (itemId == 2)
                    _worldData.EnqueueDirtGrow(nx, ny, nz, Time.GetTicksMsec() / 1000.0);

                OnChunksModified?.Invoke(modifiedChunks);
            }
        }

        private bool CheckPlayerOverlap(Vector3 placePos)
        {
            Vector3 playerMin = GlobalPosition + new Vector3(-0.3f, -1.6f, -0.3f);
            Vector3 playerMax = GlobalPosition + new Vector3(0.3f, 0.2f, 0.3f);
            Vector3 blockMax = placePos + Vector3.One;

            return playerMin.X < blockMax.X && playerMax.X > placePos.X &&
                   playerMin.Y < blockMax.Y && playerMax.Y > placePos.Y &&
                   playerMin.Z < blockMax.Z && playerMax.Z > placePos.Z;
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            if (!IsPlaying || IsModalOpen) return;

            if (@event is InputEventMouseMotion mouseMotion)
            {
                if (Input.MouseMode == Input.MouseModeEnum.Captured)
                {
                    Yaw -= mouseMotion.Relative.X * 0.0025f;
                    Pitch = Mathf.Clamp(Pitch - mouseMotion.Relative.Y * 0.0025f, -1.56f, 1.56f);
                    _camera.Rotation = new Vector3(Pitch, Yaw, 0f);
                }
            }
            else if (@event is InputEventScreenDrag screenDrag)
            {
                Yaw -= screenDrag.Relative.X * 0.005f;
                Pitch = Mathf.Clamp(Pitch - screenDrag.Relative.Y * 0.005f, -1.56f, 1.56f);
                _camera.Rotation = new Vector3(Pitch, Yaw, 0f);
            }
            else if (@event is InputEventMouseButton mouseBtn)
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
            else if (@event is InputEventKey keyEvent && !keyEvent.Echo)
            {
                if (keyEvent.Pressed)
                {
                    switch (keyEvent.Keycode)
                    {
                        case Key.W:
                        case Key.Up:
                            MoveForward = true;
                            break;
                        case Key.S:
                        case Key.Down:
                            MoveBackward = true;
                            break;
                        case Key.A:
                        case Key.Left:
                            MoveLeft = true;
                            break;
                        case Key.D:
                        case Key.Right:
                            MoveRight = true;
                            break;
                        case Key.Space:
                            JumpPressed = true;
                            break;
                        case Key.E:
                            TriggerPrimaryActionUp();
                            OnRequestOpenModal?.Invoke(false);
                            GetViewport().SetInputAsHandled();
                            break;
                        case Key.Key1:
                        case Key.Key2:
                        case Key.Key3:
                        case Key.Key4:
                        case Key.Key5:
                        case Key.Key6:
                        case Key.Key7:
                            _inventory.SelectSlot((int)(keyEvent.Keycode - Key.Key1));
                            break;
                    }
                }
                else
                {
                    switch (keyEvent.Keycode)
                    {
                        case Key.W:
                        case Key.Up:
                            MoveForward = false;
                            break;
                        case Key.S:
                        case Key.Down:
                            MoveBackward = false;
                            break;
                        case Key.A:
                        case Key.Left:
                            MoveLeft = false;
                            break;
                        case Key.D:
                        case Key.Right:
                            MoveRight = false;
                            break;
                        case Key.Space:
                            JumpPressed = false;
                            break;
                    }
                }
            }
        }

        public override void _Process(double delta)
        {
            float dt = Mathf.Min((float)delta, 0.1f);
            UpdateHandAnimation(dt);

            if (!IsPlaying || IsModalOpen)
            {
                UpdateHint("");
                if (_miningProgress > 0f) ResetMiningState();
                return;
            }

            UpdatePlayerMovement(dt);

            Vector3 forwardDir = -_camera.GlobalTransform.Basis.Z;
            VoxelHit hit = _worldData.RaycastVoxel(GlobalPosition + _cameraOffset, forwardDir, 6.5f);

            if (hit.IsHit)
            {
                _highlightMesh.Visible = true;
                _highlightMesh.Position = new Vector3(hit.BlockPos.X + 0.5f, hit.BlockPos.Y + 0.5f, hit.BlockPos.Z + 0.5f);

                int bId = ItemRegistry.BaseBlockId(hit.BlockId);
                if (bId == 7 || bId == 12)
                    UpdateHint(bId == 7 ? "Верстак: ПКМ или «Ставить»" : "Печка: ПКМ или «Ставить»");
                else
                    UpdateHint("");
            }
            else
            {
                _highlightMesh.Visible = false;
                UpdateHint("");
            }

            UpdateMining(dt, hit);
        }

        private void UpdateHint(string hint)
        {
            if (_lastHint != hint)
            {
                _lastHint = hint;
                OnInteractHintChanged?.Invoke(hint);
            }
        }

        private void UpdatePlayerMovement(float delta)
        {
            var pos = GlobalPosition;
            var chunkCoord = VoxelWorldData.WorldToChunkCoord(Mathf.FloorToInt(pos.X), Mathf.FloorToInt(pos.Z));
            if (_worldData.GetChunkVoxels(chunkCoord) == null)
                return;

            float forwardInput = (MoveForward ? -1f : 0f) + (MoveBackward ? 1f : 0f);
            float rightInput = (MoveRight ? 1f : 0f) + (MoveLeft ? -1f : 0f);

            float sinY = Mathf.Sin(Yaw);
            float cosY = Mathf.Cos(Yaw);
            float dx = rightInput * cosY + forwardInput * sinY;
            float dz = forwardInput * cosY - rightInput * sinY;

            Vector3 moveDirection = new Vector3(dx, 0f, dz);
            if (moveDirection.Length() > 0f)
            {
                moveDirection = moveDirection.Normalized();
                float stepX = moveDirection.X * 6f * delta;
                float stepZ = moveDirection.Z * 6f * delta;

                if (!_worldData.CheckCollision(new Vector3(pos.X + stepX, pos.Y + 0.01f, pos.Z)))
                    pos.X += stepX;
                if (!_worldData.CheckCollision(new Vector3(pos.X, pos.Y + 0.01f, pos.Z + stepZ)))
                    pos.Z += stepZ;
            }

            if (JumpPressed && !_isJumping)
            {
                _velocity.Y = 9f;
                _isJumping = true;
            }

            _velocity.Y -= 24f * delta;
            float ny = pos.Y + _velocity.Y * delta;

            if (_worldData.CheckCollision(new Vector3(pos.X, ny, pos.Z)))
            {
                if (_velocity.Y < 0f)
                {
                    int floorBlockY = Mathf.FloorToInt(ny - 1.6f);
                    pos.Y = floorBlockY + 1.0f + 1.601f;
                    _isJumping = false;
                }
                else if (_velocity.Y > 0f)
                {
                    int ceilBlockY = Mathf.FloorToInt(ny + 0.2f);
                    pos.Y = ceilBlockY - 0.201f;
                }
                _velocity.Y = 0f;
            }
            else
            {
                pos.Y = ny;
                _isJumping = true;
            }

            GlobalPosition = pos;

            if (GlobalPosition.Y < -15f)
            {
                Vector3 spawnPos = TerrainGenerator.GetSpawnCoords(_worldData.WorldSeed);
                SetPositionAndRotation(spawnPos, Yaw, Pitch);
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

        private void UpdateMining(float delta, VoxelHit hit)
        {
            if (!IsMiningActive || !hit.IsHit)
            {
                if (_miningProgress > 0f || _hasMiningTarget)
                    ResetMiningState();
                return;
            }

            if (!_hasMiningTarget || _miningTargetPos != hit.BlockPos)
            {
                _hasMiningTarget = true;
                _miningTargetPos = hit.BlockPos;
                _miningProgress = 0f;
            }

            // Get target block hardness
            ItemDef blockDef = default;
            bool hasBlockDef = ItemRegistry.Items.TryGetValue(hit.BlockId, out blockDef);
            float bTime = hasBlockDef ? blockDef.HardnessTime : 1f;
            ToolType bPref = hasBlockDef ? blockDef.PreferredTool : ToolType.None;
            int bTier = hasBlockDef ? blockDef.MinHarvestTier : 0;

            // Get held tool stats
            var heldStack = _inventory.HotbarSlots[_inventory.SelectedSlotIndex];
            ItemDef heldDef = default;
            bool hasHeldDef = heldStack != null && heldStack.Count > 0 && ItemRegistry.Items.TryGetValue(heldStack.Id, out heldDef);
            bool hasTool = hasHeldDef && heldDef.Tool != ToolType.None;

            int pickaxeTier = (hasTool && heldDef.Tool == ToolType.Pickaxe) ? heldDef.ToolTier : 0;
            bool canHarvest = pickaxeTier >= bTier;
            float speed = !canHarvest ? 0.35f : ((hasTool && heldDef.Tool == bPref) ? heldDef.MiningSpeed : 1.0f);

            _miningProgress += delta / Mathf.Max(0.08f, bTime / speed);
            OnMiningProgressChanged?.Invoke(Mathf.Min(1f, _miningProgress));

            if (_crackOverlayMesh != null)
            {
                _crackOverlayMesh.Visible = true;
                _crackOverlayMesh.Position = new Vector3(hit.BlockPos.X + 0.5f, hit.BlockPos.Y + 0.5f, hit.BlockPos.Z + 0.5f);
                var mat = (StandardMaterial3D)_crackOverlayMesh.MaterialOverride;
                mat.AlbedoColor = new Color(0.067f, 0.067f, 0.067f, Mathf.Min(0.68f, _miningProgress * 0.65f));
            }

            if (_miningProgress >= 1.0f)
            {
                _worldData.RemoveDirtGrow(hit.BlockPos);
                var modifiedChunks = _worldData.SetVoxel(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z, 0);
                _worldData.EnqueueDirtGrow(hit.BlockPos.X, hit.BlockPos.Y - 1, hit.BlockPos.Z, Time.GetTicksMsec() / 1000.0);
                OnChunksModified?.Invoke(modifiedChunks);

                if (hit.BlockId != 18 && canHarvest)
                {
                    int dropId = ItemRegistry.GetDropItemId(hit.BlockId);
                    if (dropId > 0)
                        _inventory.AddItem(dropId, 1);
                }

                if (hasTool)
                    _inventory.DamageHeldTool(_inventory.SelectedSlotIndex, 1);

                ResetMiningState();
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
