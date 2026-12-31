using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ToruVox.Core.Math;
using ToruVox.Core.World;

namespace ToruVox.Core.API
{
    // Server-to-client world state notifications
    public interface ISessionEvent { }
    
    public sealed record PlayerStateEvent(WorldEntityPos Position, float Yaw, float Pitch, bool IsFlying) : ISessionEvent;
    
    public sealed record BlockChangedEvent(WorldBlockPos Pos, uint NewVoxel) : ISessionEvent;
    
    public sealed record ChunkUnloadedEvent(ChunkCoord3D Coord) : ISessionEvent;
    
    public record WorldTimeEvent(long TotalTicks, long TimeOfDay, float SunIntensity, float SunAngleRadians) : ISessionEvent;
    
    public record PlayerCorrectionEvent(int SequenceId, WorldEntityPos AuthoritativePos, double VelX, double VelY, double VelZ, bool IsGrounded, bool IsInLiquid) : ISessionEvent;
}
