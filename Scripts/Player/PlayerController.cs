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
        private string _interactHint;
        private Vector3 _lastPosition;
        private Vector3 _cameraOffset = new Vector3(0, 1.6f, 0); // Eye level offset

        public override void _Ready()
        {
            // Initialize camera
            _camera = new Camera3D { Fov = 75f, Near = 0.1f, Far = 100f };
            AddChild(_camera);
            
            // Set initial rotation
            _camera.Rotation = new Vector3(Pitch, Yaw, 0f);
        }

        public void Initialize(VoxelWorldData worldData, InventorySystem inventory, ImageTexture atlasTexture)
        {
            _worldData = worldData;
            _inventory = inventory;
            _atlasTexture = atlasTexture;
            
            // Create hand group
            _handGroup = new Node3D { Position = new Vector3(0.42f, -0.34f, -0.58f), Rotation = new Vector3(0.2f, -0.5f, 0.15f) };
            AddChild(_handGroup);
            
            // Create hand sprite (quad mesh)
            _handSprite = new MeshInstance3D();
            var quadMesh = new QuadMesh { Size = new Vector2(0.34f, 0.34f) };
            _handSprite.Mesh = quadMesh;
            
            var material = new StandardMaterial3D
            {
                ShadingMode = StandardMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.1f,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest
            };
            
            _handSprite.MaterialOverride = material;
            _handGroup.AddChild(_handSprite);
            
            // Create hand default (box mesh)
            _handDefault = new MeshInstance3D();
            var boxMesh = new BoxMesh { Size = new Vector3(0.14f, 0.14f, 0.36f) };
            _handDefault.Mesh = boxMesh;
            
            var defaultMaterial = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.941f, 0.698f, 0.518f), // #f0b284
                ShadingMode = StandardMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled
            };
            
            _handDefault.MaterialOverride = defaultMaterial;
            _handGroup.AddChild(_handDefault);
            
            // Create highlight mesh (wireframe cube)
            _highlightMesh = new MeshInstance3D();
            
            // Create a wireframe cube using BoxMesh with unshaded material
            var wireBoxMesh = new BoxMesh { Size = new Vector3(1.006f, 1.006f, 1.006f), SubdivideWidth = 0, SubdivideHeight = 0, SubdivideDepth = 0 };
            
            // Create a material that shows only edges (wireframe)
            var wireMaterial = new StandardMaterial3D
            {
                AlbedoColor = new Color(0, 0, 0), // Black color
                ShadingMode = StandardMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled
            };
            
            _highlightMesh.Mesh = wireBoxMesh;
            _highlightMesh.MaterialOverride = wireMaterial;
            _highlightMesh.TopLevel = true;
            GetTree().Root.CallDeferred(Node.MethodName.AddChild, _highlightMesh);
            
            // Create crack overlay mesh
            _crackOverlayMesh = new MeshInstance3D();
            var crackMesh = new BoxMesh { Size = new Vector3(1.01f, 1.01f, 1.01f) };
            _crackOverlayMesh.Mesh = crackMesh;
            
            var crackMaterial = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.067f, 0.067f, 0.067f, 0f), // Transparent black
                ShadingMode = StandardMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha
            };
            
            _crackOverlayMesh.MaterialOverride = crackMaterial;
            _crackOverlayMesh.TopLevel = true;
            GetTree().Root.CallDeferred(Node.MethodName.AddChild, _crackOverlayMesh);
            
            // Subscribe to inventory events
            _inventory.OnInventoryChanged += UpdateHeldItemModel;
            _inventory.OnSelectedSlotChanged += _ => UpdateHeldItemModel();
            
            // Initialize position and rotation
            SetPositionAndRotation(new Vector3(0, 10, 0), 0f, 0f);
            
            // Ensure meshes are hidden initially
            _crackOverlayMesh.Visible = false;
            _highlightMesh.Visible = false;
        }

        public void SetPositionAndRotation(Vector3 pos, float yaw, float pitch)
        {
            GlobalPosition = pos;
            _velocity = Vector3.Zero;
            Yaw = yaw;
            Pitch = pitch;
            
            // Update camera rotation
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
            _miningProgress = 0f;
            OnMiningProgressChanged?.Invoke(_miningProgress);
        }

        public void TriggerPrimaryActionUp()
        {
            IsMiningActive = false;
            _miningProgress = 0f;
            OnMiningProgressChanged?.Invoke(_miningProgress);
        }

        public void TriggerSecondaryAction()
        {
            // Get target block hit
            Vector3 forwardDir = -_camera.GlobalTransform.Basis.Z;
            VoxelHit hit = _worldData.RaycastVoxel(GlobalPosition + _cameraOffset, forwardDir, 6.5f);
            
            if (!hit.IsHit)
            {
                return;
            }
            
            // Check if target block is a workbench or furnace
            int blockId = ItemRegistry.BaseBlockId(hit.BlockId);
            if (blockId == 7 || blockId == 12) // Workbench or Furnace
            {
                OnRequestOpenModal?.Invoke(blockId == 12); // true for furnace, false for workbench
                return;
            }
            
            // Check if player has a valid item in hotbar
            var selectedSlot = _inventory.HotbarSlots[_inventory.SelectedSlotIndex];
            if (selectedSlot == null || selectedSlot.Count <= 0)
            {
                return;
            }
            
            int itemId = selectedSlot.Id;
            if (!ItemRegistry.Items.TryGetValue(itemId, out var itemDef) || !itemDef.IsPlaceable)
            {
                return;
            }
            
            // Calculate placement position
            Vector3 placePos = new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z);
            placePos += new Vector3(hit.Normal.X, hit.Normal.Y, hit.Normal.Z);
            
            // Check if placement position overlaps player
            if (CheckPlayerOverlap(placePos))
            {
                return;
            }
            
            // Place block
            int orient = 0;
            if (itemId == 4) // Wood plank
            {
                orient = hit.Normal.X != 0 ? 1 : (hit.Normal.Z != 0 ? 2 : 0);
            }
            else if (itemId == 12) // Furnace
            {
                Vector3 direction = placePos - GlobalPosition;
                direction.Y = 0; // Only consider horizontal direction
                if (direction.Length() > 0)
                {
                    direction = direction.Normalized();
                    orient = Math.Sign(direction.X) != 0 ? (Math.Sign(direction.X) > 0 ? 1 : 0) : 
                             (Math.Sign(direction.Z) > 0 ? 3 : 2);
                }
            }
            
            byte voxelValue = ItemRegistry.PackVoxel(itemId, orient);
            List<Vector2I> modifiedChunks = _worldData.SetVoxel((int)placePos.X, (int)placePos.Y, (int)placePos.Z, voxelValue);
            
            // Notify about chunk modifications
            OnChunksModified?.Invoke(modifiedChunks);
            
            // Consume item from inventory
            _inventory.ConsumeSlotItem(InventorySystem.SlotArea.Hotbar, _inventory.SelectedSlotIndex, 1);
        }

        private bool CheckPlayerOverlap(Vector3 placePos)
        {
            Vector3 playerMin = GlobalPosition + new Vector3(-0.3f, -1.6f, -0.3f);
            Vector3 playerMax = GlobalPosition + new Vector3(0.3f, 0.2f, 0.3f);
            
            Vector3 blockMin = placePos + new Vector3(0, 0, 0);
            Vector3 blockMax = placePos + new Vector3(1, 1, 1);
            
            return playerMin.X < blockMax.X && playerMax.X > blockMin.X &&
                   playerMin.Y < blockMax.Y && playerMax.Y > blockMin.Y &&
                   playerMin.Z < blockMax.Z && playerMax.Z > blockMin.Z;
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            if (!IsPlaying || IsModalOpen) return;

            if (@event is InputEventMouseMotion mouseMotion)
            {
                if (Input.MouseMode == Input.MouseModeEnum.Captured)
                {
                    Yaw -= mouseMotion.Relative.X * 0.005f;
                    Pitch -= mouseMotion.Relative.Y * 0.005f;
                    
                    // Clamp pitch
                    Pitch = Mathf.Clamp(Pitch, -1.56f, 1.56f);
                    
                    _camera.Rotation = new Vector3(Pitch, Yaw, 0f);
                }
            }
            else if (@event is InputEventScreenDrag screenDrag)
            {
                if (IsPlaying && !IsModalOpen)
                {
                    Yaw -= screenDrag.Relative.X * 0.01f;
                    Pitch -= screenDrag.Relative.Y * 0.01f;
                    
                    // Clamp pitch
                    Pitch = Mathf.Clamp(Pitch, -1.56f, 1.56f);
                    
                    _camera.Rotation = new Vector3(Pitch, Yaw, 0f);
                }
            }
            else if (@event is InputEventKey keyEvent)
            {
                if (keyEvent.Pressed)
                {
                    switch (keyEvent.Keycode)
                    {
                        case Key.W:
                            MoveForward = true;
                            break;
                        case Key.S:
                            MoveBackward = true;
                            break;
                        case Key.A:
                            MoveLeft = true;
                            break;
                        case Key.D:
                            MoveRight = true;
                            break;
                        case Key.Space:
                            JumpPressed = true;
                            break;
                        case Key.E:
                            // Cycle to next hotbar slot
                            _inventory.SelectSlot((_inventory.SelectedSlotIndex + 1) % InventorySystem.HotbarSize);
                            break;
                    }
                }
                else
                {
                    switch (keyEvent.Keycode)
                    {
                        case Key.W:
                            MoveForward = false;
                            break;
                        case Key.S:
                            MoveBackward = false;
                            break;
                        case Key.A:
                            MoveLeft = false;
                            break;
                        case Key.D:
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
            if (!IsPlaying) return;

            UpdatePlayerMovement((float)delta);
            UpdateHandAnimation((float)delta);
            
            if (IsMiningActive)
            {
                Vector3 forwardDir = -_camera.GlobalTransform.Basis.Z;
                VoxelHit hit = _worldData.RaycastVoxel(GlobalPosition + _cameraOffset, forwardDir, 6.5f);
                UpdateMining((float)delta, hit);
            }
            
            // Update highlight mesh position
            Vector3 forwardDir2 = -_camera.GlobalTransform.Basis.Z;
            VoxelHit hit2 = _worldData.RaycastVoxel(GlobalPosition + _cameraOffset, forwardDir2, 6.5f);
            if (hit2.IsHit)
            {
                _highlightMesh.Visible = true;
                _highlightMesh.Position = new Vector3(hit2.BlockPos.X + 0.5f, hit2.BlockPos.Y + 0.5f, hit2.BlockPos.Z + 0.5f);
            }
            else
            {
                _highlightMesh.Visible = false;
            }
        }

        private void UpdatePlayerMovement(float delta)
        {
            // Handle movement input
            float forwardInput = (MoveForward ? -1f : 0f) + (MoveBackward ? 1f : 0f);
            float rightInput = (MoveRight ? 1f : 0f) + (MoveLeft ? -1f : 0f);

            // Calculate movement direction
            float sinY = Mathf.Sin(Yaw);
            float cosY = Mathf.Cos(Yaw);
            float dx = rightInput * cosY + forwardInput * sinY;
            float dz = forwardInput * cosY - rightInput * sinY;

            // Apply movement
            Vector3 moveDirection = new Vector3(dx, 0, dz);
            if (moveDirection.Length() > 0)
            {
                moveDirection = moveDirection.Normalized();
                _velocity.X = moveDirection.X * 6f;
                _velocity.Z = moveDirection.Z * 6f;
            }

            // Apply gravity
            _velocity.Y -= 24f * delta;

            // Handle jumping
            if (JumpPressed && !_isJumping)
            {
                _velocity.Y = 9f;
                _isJumping = true;
            }

            // Update position
            Vector3 newPosition = GlobalPosition + _velocity * delta;

            // Check collision
            if (_worldData.CheckCollision(newPosition))
            {
                // Simple collision response - stop movement in that direction
                if (Math.Abs(_velocity.X) > 0.1f)
                {
                    _velocity.X = 0;
                }
                if (Math.Abs(_velocity.Z) > 0.1f)
                {
                    _velocity.Z = 0;
                }
                
                // Handle vertical collision
                if (_velocity.Y < 0)
                {
                    _isJumping = false;
                    _velocity.Y = 0;
                }
            }
            else
            {
                GlobalPosition = newPosition;
            }

            // Respawn if player falls too far
            if (GlobalPosition.Y < -15f)
            {
                Vector3 spawnPos = TerrainGenerator.GetSpawnCoords(_worldData.WorldSeed);
                SetPositionAndRotation(spawnPos, Yaw, Pitch);
            }
        }

        private void UpdateHandAnimation(float delta)
        {
            if (IsMiningActive)
            {
                // Simulate mining swing animation
                float swingTime = _miningProgress * 14f;
                float s = Mathf.Sin(swingTime);

                _handGroup.Rotation = new Vector3(
                    0.2f - Mathf.Abs(s) * 0.85f,
                    _handGroup.Rotation.Y,
                    0.15f + s * 0.25f
                );
            }
            else
            {
                // Smooth return to idle position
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
                if (_miningProgress > 0)
                {
                    _miningProgress = 0f;
                    OnMiningProgressChanged?.Invoke(_miningProgress);
                }
                return;
            }

            // Get held item
            var selectedSlot = _inventory.HotbarSlots[_inventory.SelectedSlotIndex];
            int itemId = selectedSlot?.Id ?? 0;
            
            if (!ItemRegistry.Items.TryGetValue(itemId, out var itemDef))
            {
                return;
            }

            // Calculate mining progress
            float blockHardness = itemDef.HardnessTime;
            float toolSpeed = itemDef.MiningSpeed;
            
            // Get tool type and check if it can harvest the block
            bool canHarvest = false;
            if (itemDef.Tool == ToolType.None)
            {
                canHarvest = true; // No tool required
            }
            else if (itemDef.Tool == ToolType.Pickaxe && itemDef.PreferredTool == ToolType.Pickaxe)
            {
                canHarvest = true;
            }
            else if (itemDef.Tool == ToolType.Axe && itemDef.PreferredTool == ToolType.Axe)
            {
                canHarvest = true;
            }
            else if (itemDef.Tool == ToolType.Shears && itemDef.PreferredTool == ToolType.Shears)
            {
                canHarvest = true;
            }

            // Calculate mining speed
            float speed = canHarvest ? toolSpeed : 0.35f;
            
            _miningProgress += delta / Mathf.Max(0.08f, blockHardness / speed);
            
            // Clamp progress to 1.0
            if (_miningProgress > 1.0f)
            {
                _miningProgress = 1.0f;
            }
            
            OnMiningProgressChanged?.Invoke(_miningProgress);
            
            // Update crack overlay
            if (_crackOverlayMesh != null)
            {
                _crackOverlayMesh.Visible = true;
                _crackOverlayMesh.Position = new Vector3(hit.BlockPos.X + 0.5f, hit.BlockPos.Y + 0.5f, hit.BlockPos.Z + 0.5f);
                
                // Set opacity based on progress
                float opacity = Mathf.Min(0.68f, _miningProgress * 0.65f);
                var material = (StandardMaterial3D)_crackOverlayMesh.MaterialOverride;
                material.AlbedoColor = new Color(material.AlbedoColor.R, material.AlbedoColor.G, material.AlbedoColor.B, opacity);
            }

            // Check if mining is complete
            if (_miningProgress >= 1.0f)
            {
                // Remove block
                _worldData.SetVoxel(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z, 0);
                
                // Drop item
                int dropId = ItemRegistry.GetDropItemId(hit.BlockId);
                if (dropId != 0)
                {
                    _inventory.AddItem(dropId, 1);
                }
                
                // Damage tool if needed
                if (ItemRegistry.IsToolItem(itemId))
                {
                    _inventory.DamageHeldTool(_inventory.SelectedSlotIndex, 1);
                }
                
                // Reset mining state
                IsMiningActive = false;
                _miningProgress = 0f;
                OnMiningProgressChanged?.Invoke(_miningProgress);
                
                if (_crackOverlayMesh != null)
                {
                    _crackOverlayMesh.Visible = false;
                }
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