using Content.Client._Codex.Particles;
using Content.IntegrationTests.Fixtures;
using Content.Server.Decals;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Robust.Client.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using System.Linq;

namespace Content.IntegrationTests.Tests._Codex;

public sealed class FluidParticlesStartupTest : GameTest
{
    private static readonly ProtoId<DamageTypePrototype> Slash = "Slash";

    [Test]
    public async Task ClientStartsWithParticlesOverlay()
    {
        await Client.WaitAssertion(() =>
        {
            var overlays = Client.ResolveDependency<IOverlayManager>();
            Assert.That(overlays.HasOverlay<FluidParticlesOverlay>(), Is.True);
        });
    }

    [Test]
    public async Task BleedingCreatesFloorSplatter()
    {
        await CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var tile = TestMap.Tile.GridIndices;
            var position = new EntityCoordinates(TestMap.Grid, tile.X + 0.5f, tile.Y + 0.5f);
            var human = SSpawnAtPosition("MobHuman", position);
            var damage = new DamageSpecifier(SProtoMan.Index(Slash), 20);
            Assert.That(Server.System<DamageableSystem>().TryChangeDamage(human, damage, ignoreResistances: true), Is.True);

            var decals = Server.System<DecalSystem>().GetDecalsInRange(TestMap.Grid, position.Position, 1f,
                decal => decal.Id.StartsWith("CodexBloodSplatter"));
            Assert.That(decals.Any(), Is.True);
        });
    }
}
