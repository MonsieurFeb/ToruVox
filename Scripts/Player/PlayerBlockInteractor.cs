using System;
using System.Collections.Generic;
using Godot;

namespace ToruVox
{
    public sealed class PlayerBlockInteractor
    {
        public event Action<float> OnMiningProgressChanged;
        public event Action<bool> OnRequestOpenModal;
        public event Action<List<Vector2I>> OnChunksModified;

        private PlayerController _player = null!;
        private Camera3D _camera = null!;
        private VoxelWorldData _worldData = null!;
        private InventorySystem _inventory = null!;
        private Vector3 _cameraOffset;

        private MeshInstance3D _highlightMesh = null!;
        private MeshInstance3D _crackOverlayMesh = null!;

        private float _miningProgress;
        private Vector3I _miningTargetPos;
        private bool _hasMiningTarget;

        public void Initialize(
            PlayerController player,
            Camera3D camera,
            VoxelWorldData worldData,
            InventorySystem inventory,
            Vector3 cameraOffset)
        {
            _player = player;
            _camera = camera;
            _worldData = worldData;
            _inventory = inventory;
            _cameraOffset = cameraOffset;

            BuildVisualOverlays();
        }

        private void BuildVisualOverlays()
        {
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
            _player.AddChild(_highlightMesh);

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
            _player.AddChild(_crackOverlayMesh);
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

        public void ResetMiningState()
        {
            _hasMiningTarget = false;
            _miningProgress = 0f;
            OnMiningProgressChanged?.Invoke(0f);
            if (_crackOverlayMesh != null)
                _crackOverlayMesh.Visible = false;
        }

        public string UpdateTargetAndMining(float dt, bool isMiningActive)
        {
            if (_worldData == null || _camera == null) return "";

            Vector3 forwardDir = -_camera.GlobalTransform.Basis.Z;
            VoxelHit hit = _worldData.RaycastVoxel(_player.GlobalPosition + _cameraOffset, forwardDir, 6.5f);

            string hint = "";
            if (hit.IsHit)
            {
                _highlightMesh.Visible = true;
                _highlightMesh.Position = new Vector3(hit.BlockPos.X + 0.5f, hit.BlockPos.Y + 0.5f, hit.BlockPos.Z + 0.5f);

                int bId = ItemRegistry.BaseBlockId(hit.BlockId);
                if (bId == 7 || bId == 12)
                    hint = bId == 7 ? "Верстак: ПКМ или «Ставить»" : "Печка: ПКМ или «Ставить»";
            }
            else
            {
                _highlightMesh.Visible = false;
            }

            UpdateMining(dt, isMiningActive, hit);
            return hint;
        }

        public void TriggerSecondaryAction()
        {
            if (_worldData == null || _inventory == null) return;

            Vector3 forwardDir = -_camera.GlobalTransform.Basis.Z;
            VoxelHit hit = _worldData.RaycastVoxel(_player.GlobalPosition + _cameraOffset, forwardDir, 6.5f);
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
                    float dx = (nx + 0.5f) - _player.GlobalPosition.X;
                    float dz = (nz + 0.5f) - _player.GlobalPosition.Z;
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
            Vector3 playerMin = _player.GlobalPosition + new Vector3(-0.3f, -1.6f, -0.3f);
            Vector3 playerMax = _player.GlobalPosition + new Vector3(0.3f, 0.2f, 0.3f);
            Vector3 blockMax = placePos + Vector3.One;

            return playerMin.X < blockMax.X && playerMax.X > placePos.X &&
                   playerMin.Y < blockMax.Y && playerMax.Y > placePos.Y &&
                   playerMin.Z < blockMax.Z && playerMax.Z > placePos.Z;
        }

        private void UpdateMining(float delta, bool isMiningActive, VoxelHit hit)
        {
            if (!isMiningActive || !hit.IsHit)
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

            ItemDef blockDef = default;
            bool hasBlockDef = ItemRegistry.Items.TryGetValue(hit.BlockId, out blockDef);
            float bTime = hasBlockDef ? blockDef.HardnessTime : 1f;
            ToolType bPref = hasBlockDef ? blockDef.PreferredTool : ToolType.None;
            int bTier = hasBlockDef ? blockDef.MinHarvestTier : 0;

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
    }
}
