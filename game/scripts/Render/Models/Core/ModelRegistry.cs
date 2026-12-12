using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Content key to model. One line per model, grouped by family: adding a model is adding its file and one line here.
/// Skinned characters are the exception: <see cref="RigCatalog"/> finds their .glb files, no line to add.
/// A key without a model (new content) gets a team-coloured placeholder box, so content can land before its art.
/// </summary>
public static class ModelRegistry
{
    public static readonly IReadOnlyList<ModelSpec> All =
    [
        // Personnages
        WorkerModel.Spec, InfantryModel.Spec, SniperModel.Spec, MedicModel.Spec, GeniusModel.Spec,
        .. RigCatalog.Specs, // personnages squelettés <rôle>_<nation>, trouvés tout seuls dans game/assets/models
        // Véhicules
        TankModel.Spec, DroneModel.Spec, ArtilleryModel.Spec, ReconModel.Spec, AntiAirModel.Spec,
        CombatRobotModel.Spec, // the AI's units (12 December 2026), a simple shape
        // Bâtiments civils
        HqModel.Spec, HousingModel.Spec, BusinessModel.Spec,
        .. HqModel.Regional, .. HousingModel.Regional, // styles régionaux (ArchitectureStyles), essai du 12/12/2026
        // Énergie et ressources
        FarmModel.Spec, MineModel.Spec, ThermalModel.Spec, SolarModel.Spec, FusionModel.Spec,
        RecyclingModel.Spec, // forme provisoire
        DikeModel.Spec, CoolingModel.Spec, // Parades climatiques (biomes v2)
        // Militaire et spatial
        BarracksModel.Spec, FactoryModel.Spec, SpaceportModel.Spec, TowerModel.Spec,
        WallModel.Spec, GateModel.Spec, // Murs et portes (M2)
        // Nature
        ForestModel.Spec, OreModel.Spec,
        ForestModel.Desert, ForestModel.Tundra, ForestModel.Jungle, ForestModel.Savanna, // Earth biomes
        OreModel.Desert, OreModel.Snow, OreModel.Jungle,
        // Terre, âge 2 (lot C)
        NanofactoryModel.Spec, DataCenterModel.Spec, CaptiveStarModel.Spec, LaunchPadModel.Spec,
        // Orbite, âge 2 (lot C) ; les gisements restent en primitives
        DockModel.Spec, PlatformModel.Spec, PetalModel.Spec,
        CargoModel.Spec, FighterModel.Spec, FrigateModel.Spec, TorpedoModel.Spec,
        ConstellationModel.Spec, StationModuleModel.Spec, ReturnCapsuleModel.Spec, SwarmSeedModel.Spec,
        OrbitalHabitatModel.Spec, // lot E2
        OrbitModels.Regolith, OrbitModels.Asteroid, OrbitModels.MetalAsteroid, OrbitModels.MetalCore,
        // Système solaire, âge 3 (lot 9)
        StellarForgeModel.Spec, SwarmSegmentModel.Spec, StellarYardModel.Spec, ScoopStationModel.Spec, ComputeSubstrateModel.Spec,
        BeamLanceModel.Spec, GreatBeamModel.Spec,
        ConstructionSwarmModel.Spec, CorvetteModel.Spec, DroneSwarmModel.Spec, StellarFrigateModel.Spec, SolarSailModel.Spec, TugModel.Spec,
        ReturnShuttleModel.Spec,
        SolarHabitatModel.Spec, SolarFoundryModel.Spec, // lot E2
        // Galaxie, âge 4
        PortalModel.Spec, // lot 6d
    ];

    private static readonly Dictionary<string, ModelSpec> ByKey = All.ToDictionary(s => s.Key);

    public static ModelSpec? Find(string key) => ByKey.GetValueOrDefault(key);

    public static ModelSpec Get(string key, ModelKind kind) => Find(key) ?? PlaceholderModel.SpecFor(key, kind);

    public static Model Create(string key, ModelKind kind, int owner, int seed) => Get(key, kind).Create(owner, seed);
}

/// <summary>A plain box in the owner's colour, for content keys that have no model yet.</summary>
public sealed class PlaceholderModel : Model
{
    private readonly bool _building;

    public static ModelSpec SpecFor(string key, ModelKind kind) => kind == ModelKind.Building
        ? new(key, kind, 1f, 2, (o, s) => new PlaceholderModel(key, o, s, new Vector3(1.8f, 1f, 1.8f), true))
        : new(key, kind, 1f, 1, (o, s) => new PlaceholderModel(key, o, s, new Vector3(0.4f, 0.4f, 0.4f), false));

    private PlaceholderModel(string key, int owner, int seed, Vector3 size, bool building) : base(key, owner, seed)
    {
        _building = building;
        ModelKit.Box(Root, size, new Vector3(0, size.Y / 2, 0), ModelKit.Team(owner));
    }

    public override void Animate(in ModelState s)
    {
        if (_building) ModelKit.Grow(Root, s);
    }
}
