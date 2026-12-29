namespace ToruVox.Core.Modding;

// Client-side module entry point for registering visual assets
public interface IClientModule
{
    void RegisterClientAssets(object clientAssetContext);
}