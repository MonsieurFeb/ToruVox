namespace ToruVox.Core.Modding;

public interface IGameModule
{
    void RegisterContent(GameContentContext context);
    void PostInit(GameContentContext context);
}