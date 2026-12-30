using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ToruVox.Core.Math;
using ToruVox.Core.World;

namespace ToruVox.Core.API
{
    // Client-to-server input commands
    public interface IClientCommand { }
    
    public sealed record MovePlayerCommand(WorldEntityPos TargetPosition, float Yaw, float Pitch) : IClientCommand;
    
    public sealed record BreakBlockCommand(WorldBlockPos Pos) : IClientCommand;
    
    public sealed record PlaceBlockCommand(WorldBlockPos Pos, uint BlockRuntimeId) : IClientCommand;
    
    public sealed record ToggleFlyCommand() : IClientCommand;
    
    public record InputStateCommand(int SequenceId, float MoveForward, float MoveRight, float Yaw, float Pitch, bool Jump, bool Sneak, float DeltaTime) : IClientCommand;
}