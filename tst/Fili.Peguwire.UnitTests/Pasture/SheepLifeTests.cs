using Fili.Peguwire.Pasture;

namespace Fili.Peguwire.UnitTests;

/// <summary>A sheep's life between facts (design 23 §N): it ambles, inside its own spot, the same way every time.</summary>
public class SheepLifeTests
{
    static List<(int X, int Y, Facing Facing, bool Walking)> Walk(int seed, int steps)
    {
        var life = new SheepLife(seed);
        var path = new List<(int, int, Facing, bool)>(steps);
        for (var i = 0; i < steps; i++)
        {
            life.Step();
            path.Add((life.X, life.Y, life.Facing, life.Walking));
        }
        return path;
    }

    [Fact]
    public void It_never_leaves_its_spot_however_long_it_ambles()
    {
        foreach (var seed in Enumerable.Range(0, 20))
            Assert.All(Walk(seed, 5000), p =>
            {
                Assert.InRange(p.X, SheepLife.MinX, SheepLife.MaxX);
                Assert.InRange(p.Y, SheepLife.MinY, SheepLife.MaxY);
            });
        // Inside the spot with room for the sprite, its picture above it and the dog and gate beside it.
        Assert.True(SheepLife.MaxX + 16 <= SheepLife.SpotWidth && SheepLife.MinY >= 10);
    }

    [Fact]
    public void Told_it_may_not_set_off_it_waits_its_turn_and_a_walk_under_way_finishes()
    {
        var life = new SheepLife(5);
        for (var i = 0; i < 1000; i++)
        {
            life.Step(mayStart: false);
            Assert.False(life.Walking);
        }

        // Allowed again, it soon sets off; once walking, a refusal no longer stops it.
        var steps = 0;
        while (!life.Walking && steps++ < 100)
            life.Step();
        Assert.True(life.Walking);
        while (life.Walking && steps++ < 200)
            life.Step(mayStart: false);
        Assert.False(life.Walking);
        Assert.NotEqual((SheepLife.HomeX, SheepLife.HomeY), (life.X, life.Y));
    }

    [Fact]
    public void It_walks_somewhere_and_stands_a_while_in_between()
    {
        var path = Walk(3, 2000);

        Assert.True(path.Select(p => (p.X, p.Y)).Distinct().Count() > 5, "it went nowhere");
        Assert.Contains(path, p => !p.Walking);
        Assert.Contains(path, p => p.Walking);
    }

    [Fact]
    public void It_faces_the_way_it_walks()
    {
        var path = Walk(11, 3000);

        foreach (var (before, after) in path.Zip(path.Skip(1)))
        {
            if (after.X > before.X)
                Assert.Equal(Facing.Right, after.Facing);
            else if (after.X < before.X)
                Assert.Equal(Facing.Left, after.Facing);
            else if (after.Y > before.Y)
                Assert.Equal(Facing.Down, after.Facing);
            else if (after.Y < before.Y)
                Assert.Equal(Facing.Up, after.Facing);
        }
    }

    [Fact]
    public void A_seed_walks_the_same_way_every_time_and_another_walks_its_own()
    {
        Assert.Equal(Walk(7, 1000), Walk(7, 1000));
        Assert.NotEqual(Walk(7, 1000), Walk(8, 1000));
    }

    [Fact]
    public void A_fact_sends_it_home_at_once_standing_and_facing_right()
    {
        var life = new SheepLife(5);
        for (var i = 0; i < 500 && (life.X, life.Y) == (SheepLife.HomeX, SheepLife.HomeY); i++)
            life.Step();
        Assert.NotEqual((SheepLife.HomeX, SheepLife.HomeY), (life.X, life.Y));

        life.GoHome();

        Assert.Equal((SheepLife.HomeX, SheepLife.HomeY, Facing.Right, false, 0), (life.X, life.Y, life.Facing, life.Walking, life.Frame));
    }

    [Fact]
    public void A_sheep_s_seed_comes_from_its_name_the_same_on_every_run()
    {
        // FNV-1a's published value for "a", so the seed never depends on the process's string hashing.
        Assert.Equal(unchecked((int)0xE40C292Cu), SheepLife.SeedOf("a"));
        Assert.NotEqual(SheepLife.SeedOf("t1"), SheepLife.SeedOf("t2"));
    }
}
