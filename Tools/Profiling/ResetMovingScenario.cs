using ProjectD.Monsters;
using UnityEngine;
if (!Application.isPlaying || GameObject.Find("[Profile] Combat Scenario") == null) throw new System.InvalidOperationException("Run the combat setup in Play mode first.");
var pool = MonsterPool.Instance;
var active = MonsterUnit.ActiveMonsters.ToArray();
var definitions = active.Select(x => x.Data).ToArray();
foreach (var monster in active) pool.Return(monster);
for (int i = 0; i < definitions.Length; i++) {
    var position = new Vector3(12f + (i % 10) * .7f, -3.6f + (i / 10) * 1.1f, 0f);
    if (!pool.TryRent(definitions[i], position, Quaternion.identity, Vector3.one * .7f, out var monster))
        throw new System.Exception("Unable to restart moving scenario " + i);
}
Physics2D.SyncTransforms();
return new {monsters=MonsterUnit.ActiveMonsters.Count, created=pool.CreatedCount, reused=pool.ReusedCount, misses=pool.PoolMissCount};
