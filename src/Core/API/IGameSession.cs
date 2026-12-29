using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ToruVox.Core.Math;
using ToruVox.Core.World;

namespace ToruVox.Core.API
{
    // Simulation boundary interface for sending commands and polling events/snapshots
    public interface IGameSession : IDisposable
    {
        void Start();
        
        void SendCommand(IClientCommand command);
        
        bool TryDequeueEvent(out ISessionEvent? sessionEvent);
        
        bool TryDequeueChunkSnapshot(out ChunkSnapshot? snapshot);
    }
}