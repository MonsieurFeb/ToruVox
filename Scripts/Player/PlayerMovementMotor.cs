using Godot;

namespace ToruVox
{
    public sealed class PlayerMovementMotor
    {
        private PlayerController _player = null!;
        private VoxelWorldData _worldData = null!;

        private Vector3 _velocity;
        private bool _isJumping;

        public void Initialize(PlayerController player, VoxelWorldData worldData)
        {
            _player = player;
            _worldData = worldData;
        }

        public void ResetVelocity()
        {
            _velocity = Vector3.Zero;
            _isJumping = false;
        }

        public void UpdateMovement(float delta)
        {
            if (_worldData == null) return;

            var pos = _player.GlobalPosition;
            var chunkCoord = VoxelWorldData.WorldToChunkCoord(Mathf.FloorToInt(pos.X), Mathf.FloorToInt(pos.Z));
            if (_worldData.GetChunkVoxels(chunkCoord) == null)
                return;

            float forwardInput = (_player.MoveForward ? -1f : 0f) + (_player.MoveBackward ? 1f : 0f);
            float rightInput = (_player.MoveRight ? 1f : 0f) + (_player.MoveLeft ? -1f : 0f);

            float sinY = Mathf.Sin(_player.Yaw);
            float cosY = Mathf.Cos(_player.Yaw);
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

            if (_player.JumpPressed && !_isJumping)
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

            _player.GlobalPosition = pos;

            if (_player.GlobalPosition.Y < -15f)
            {
                Vector3 spawnPos = TerrainGenerator.GetSpawnCoords(_worldData.WorldSeed);
                _player.SetPositionAndRotation(spawnPos, _player.Yaw, _player.Pitch);
            }
        }
    }
}
