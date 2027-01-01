using Godot;

namespace ToruVox.Client.Render
{
    public partial class SkyAndDayNightController : Node
    {
        private DirectionalLight3D? _sunLight;
        private WorldEnvironment? _worldEnv;
        private ProceduralSkyMaterial? _skyMaterial;
        private MeshInstance3D? _sunQuad;
        private ChunkRenderPool? _renderPool;

        public void Initialize(DirectionalLight3D? sunLight, WorldEnvironment? worldEnv, ChunkRenderPool renderPool)
        {
            _renderPool = renderPool;

            // Сбрасываем возможный перекрывающий Environment на активной камере
            var cam = GetViewport()?.GetCamera3D();
            if (cam != null)
                cam.Environment = null;

            if (sunLight == null)
            {
                sunLight = new DirectionalLight3D { Name = "SunLight" };
                AddChild(sunLight);
            }
            _sunLight = sunLight;

            if (worldEnv == null)
            {
                worldEnv = new WorldEnvironment { Name = "WorldEnvironment" };
                AddChild(worldEnv);
            }
            _worldEnv = worldEnv;

            if (_worldEnv.Environment == null)
                _worldEnv.Environment = new Godot.Environment();

            _worldEnv.Environment.BackgroundMode = Godot.Environment.BGMode.Sky;
            if (_worldEnv.Environment.Sky == null)
                _worldEnv.Environment.Sky = new Sky();

            _skyMaterial = new ProceduralSkyMaterial
            {
                SunAngleMax = 0.0f, // убираем размытый блик, рисуем свой воксельный квадрат солнца
                SkyCurve = 0.12f,
                GroundCurve = 0.04f
            };
            _worldEnv.Environment.Sky.SkyMaterial = _skyMaterial;

            // Создаём воксельное квадратное солнце, привязанное к направлению _sunLight
            _sunQuad = new MeshInstance3D
            {
                Name = "VoxelSun",
                Mesh = new QuadMesh { Size = new Vector2(14f, 14f) },
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    AlbedoColor = new Color(1.0f, 0.96f, 0.78f)
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(0f, 0f, 140f)
            };
            _sunLight.AddChild(_sunQuad);
        }

        public void ApplyWorldTime(float skyLightMultiplier, int timeOfDayTicks)
        {
            _renderPool?.SetSkyLightMultiplier(skyLightMultiplier);

            if (_sunLight != null)
            {
                _sunLight.LightEnergy = Mathf.Lerp(0.05f, 1.2f, skyLightMultiplier);

                // Сутки = 24000 тиков, полдень (6000) -> солнце в зените (-90 град.)
                float sunAngleDeg = ((timeOfDayTicks % 24000) / 24000.0f) * 360.0f;
                _sunLight.RotationDegrees = new Vector3(-sunAngleDeg, -30.0f, 0.0f);
            }

            if (_sunQuad != null)
            {
                _sunQuad.Visible = skyLightMultiplier > 0.08f;
            }

            // Единый цвет горизонта и нижней полусферы, чтобы дальние холмы сливались с фоном без силуэтов
            Color topColor = new Color(0.01f, 0.015f, 0.04f).Lerp(new Color(0.24f, 0.50f, 0.88f), skyLightMultiplier);
            Color horizonColor = new Color(0.02f, 0.025f, 0.05f).Lerp(new Color(0.58f, 0.78f, 0.92f), skyLightMultiplier);
            Color bottomColor = new Color(0.018f, 0.022f, 0.045f).Lerp(new Color(0.54f, 0.74f, 0.89f), skyLightMultiplier);

            if (_skyMaterial != null)
            {
                _skyMaterial.SkyTopColor = topColor;
                _skyMaterial.SkyHorizonColor = horizonColor;
                _skyMaterial.GroundHorizonColor = horizonColor;
                _skyMaterial.GroundBottomColor = bottomColor;
            }

            // Синхронизируем цвет тумана чанков с цветом горизонта (в linear для unshaded шейдера)
            _renderPool?.SetFogColor(horizonColor.SrgbToLinear());
        }
    }
}
