using ProjectD.DicePlacement;
using ProjectD.Monsters;
using ProjectD.Combat;
using ProjectD.Gameplay;
using UnityEditor;
using UnityEngine;

if (!Application.isPlaying) throw new System.InvalidOperationException("Start Play mode before creating the profiling scenario.");
if (GameObject.Find("[Profile] Combat Scenario") != null) throw new System.InvalidOperationException("Restart Play mode before running this scenario again.");
foreach (var oldDice in Object.FindObjectsByType<DiceUnit>(FindObjectsSortMode.None)) oldDice.gameObject.SetActive(false);
var existingPool = MonsterPool.Instance;
foreach (var oldMonster in Object.FindObjectsByType<MonsterUnit>(FindObjectsSortMode.None)) {
    existingPool.Return(oldMonster);
    if (oldMonster.gameObject.activeSelf) oldMonster.gameObject.SetActive(false);
}
var root = new GameObject("[Profile] Combat Scenario");
var normal = AssetDatabase.LoadAssetAtPath<DiceData>("Assets/ScriptableObjects/Dice/NormalDiceData.asset");
var bomb = AssetDatabase.LoadAssetAtPath<DiceData>("Assets/ScriptableObjects/Dice/BombDiceData.asset");
var dicePrefab = AssetDatabase.LoadAssetAtPath<DiceUnit>("Assets/Prefabs/DiceUnit.prefab");
var source1 = AssetDatabase.LoadAssetAtPath<MonsterData>("Assets/ScriptableObjects/Monsters/BudFireData.asset");
var source2 = AssetDatabase.LoadAssetAtPath<MonsterData>("Assets/ScriptableObjects/Monsters/WalkerMushroomData.asset");
var enemy1 = Object.Instantiate(source1); var enemy2 = Object.Instantiate(source2);
foreach (var enemy in new[] { enemy1, enemy2 }) {
    var properties = new SerializedObject(enemy);
    properties.FindProperty("maxHealth").floatValue = 100000f;
    properties.FindProperty("attackDamage").floatValue = 0f;
    properties.ApplyModifiedPropertiesWithoutUndo();
}
var pool = MonsterPool.Instance;
pool.Prewarm(enemy1); pool.Prewarm(enemy2);
ProjectilePool.Instance.Prewarm(((ProjectileDiceAbilityData)normal.Ability).Projectile);
ProjectilePool.Instance.Prewarm(((ProjectileDiceAbilityData)bomb.Ability).Projectile);
for (int i = 0; i < 20; i++) {
    var p = new Vector3(-7f + (i % 5) * 1.5f, -3.5f + (i / 5) * 1.4f, 0f);
    var dice = Object.Instantiate(dicePrefab, p, Quaternion.identity, root.transform);
    dice.Summon((i % 2 == 0) ? normal : bomb, 1 + i % 6);
}
for (int i = 0; i < 60; i++) {
    var enemy = (i % 2 == 0) ? enemy1 : enemy2;
    var p = new Vector3(5f + (i % 10) * .7f, -3.6f + (i / 10) * 1.1f, 0f);
    if (!pool.TryRent(enemy, p, Quaternion.identity, Vector3.one * .7f, out var monster))
        throw new System.Exception("Unable to spawn profiler monster " + i);
}
Physics2D.SyncTransforms();
GameSession.Active.StartWave();
return new { dice = DiceUnit.ActiveDice.Count, monsters = MonsterUnit.ActiveMonsters.Count,
    poolCreated = pool.CreatedCount, poolMisses = pool.PoolMissCount, fpsTarget = Application.targetFrameRate,
    vSync = QualitySettings.vSyncCount, screen = Screen.width + "x" + Screen.height,
    unity = Application.unityVersion, os = SystemInfo.operatingSystem,
    cpu = SystemInfo.processorType, gpu = SystemInfo.graphicsDeviceName };
