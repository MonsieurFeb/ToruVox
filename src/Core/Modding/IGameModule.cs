namespace ToruVox.Core.Modding;

// Server-side module entry point for registering content and post-init hooks
public interface IGameModule
{
    void RegisterContent(GameContentContext context);
    void PostInit(GameContentContext context);
}