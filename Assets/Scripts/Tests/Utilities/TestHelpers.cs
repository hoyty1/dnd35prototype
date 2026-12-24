using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Utilities
{
    /// <summary>
    /// Shared helper methods for runtime test scripts.
    /// </summary>
    public static class TestHelpers
    {
        public static void EnsureCoreDatabasesInitialized()
        {
            RaceDatabase.Init();
            ClassRegistry.Init();
            ItemDatabase.Init();
            FeatDefinitions.Init();
            SpellDatabase.Init();
        }

        public static CharacterStats CreateStats(
            string name = "Test Character",
            int level = 3,
            string characterClass = "Fighter",
            int str = 14,
            int dex = 12,
            int con = 12,
            int wis = 10,
            int intelligence = 10,
            int cha = 10,
            int bab = 3,
            string raceName = "Human")
        {
            int safeLevel = Mathf.Max(1, level);
            int derivedHitDieHp = Mathf.Max(1, (safeLevel * 4) + ((con - 10) / 2));

            return new CharacterStats(
                name,
                safeLevel,
                characterClass,
                str,
                dex,
                con,
                wis,
                intelligence,
                cha,
                bab,
                0,
                0,
                8,
                1,
                0,
                6,
                1,
                derivedHitDieHp,
                raceName);
        }

        public static CharacterController CreateCharacter(
            string name = "Test Character",
            string characterClass = "Fighter",
            int level = 3,
            int str = 14,
            int dex = 12,
            int con = 12,
            int wis = 10,
            int intelligence = 10,
            int cha = 10,
            int bab = 3,
            Vector2Int? gridPosition = null)
        {
            EnsureCoreDatabasesInitialized();

            var go = new GameObject($"{name}_TestGO");
            var controller = go.AddComponent<CharacterController>();
            var inventory = go.AddComponent<InventoryComponent>();

            CharacterStats stats = CreateStats(
                name: name,
                level: level,
                characterClass: characterClass,
                str: str,
                dex: dex,
                con: con,
                wis: wis,
                intelligence: intelligence,
                cha: cha,
                bab: bab);

            controller.Init(stats, gridPosition ?? Vector2Int.zero, null, null);
            inventory.Init(stats);
            return controller;
        }

        public static CharacterController CreateWarrior(string name = "Test Warrior", int level = 5)
        {
            int safeLevel = Mathf.Max(1, level);
            return CreateCharacter(
                name: name,
                characterClass: "Fighter",
                level: safeLevel,
                str: 18,
                dex: 14,
                con: 14,
                wis: 10,
                intelligence: 10,
                cha: 10,
                bab: safeLevel);
        }

        public static CharacterController CreateRogue(string name = "Test Rogue", int level = 5)
        {
            int safeLevel = Mathf.Max(1, level);
            return CreateCharacter(
                name: name,
                characterClass: "Rogue",
                level: safeLevel,
                str: 12,
                dex: 18,
                con: 12,
                wis: 10,
                intelligence: 14,
                cha: 12,
                bab: Mathf.Max(0, safeLevel - 1));
        }

        public static CharacterController CreateCleric(string name = "Test Cleric", int level = 5)
        {
            int safeLevel = Mathf.Max(1, level);
            return CreateCharacter(
                name: name,
                characterClass: "Cleric",
                level: safeLevel,
                str: 14,
                dex: 10,
                con: 14,
                wis: 18,
                intelligence: 10,
                cha: 14,
                bab: Mathf.Max(0, safeLevel - 1));
        }

        public static void SetGridPosition(CharacterController character, int x, int y)
        {
            if (character == null)
                return;

            character.GridPosition = new Vector2Int(x, y);
            character.transform.position = new Vector3(x * 5f, 0f, y * 5f);
        }

        public static float GetDistance(CharacterController a, CharacterController b)
        {
            if (a == null || b == null)
                return 0f;

            return Vector3.Distance(a.transform.position, b.transform.position);
        }

        /// <summary>
        /// Puts a longsword in <paramref name="character"/>'s main hand (adding and initialising an inventory when the fixture
        /// has none), so it is armed in the PHB p.139 sense and threatens (CharacterController.IsArmedAgainstUnarmedAttacks;
        /// combat basics step 8, CMB-268: an empty-handed creature without Improved Unarmed Strike or a natural weapon
        /// threatens nothing). Returns the character.
        /// </summary>
        public static CharacterController Arm(CharacterController character)
        {
            if (character == null || character.Stats == null)
                return character;
            InventoryComponent invComp = character.GetComponent<InventoryComponent>();
            if (invComp == null)
            {
                invComp = character.gameObject.AddComponent<InventoryComponent>();
                invComp.Init(character.Stats);
            }
            if (invComp.CharacterInventory == null)
                invComp.Init(character.Stats);
            global::Inventory inv = invComp.CharacterInventory;
            inv.RightHandSlot = ItemDatabase.CloneItem(ItemID.WeaponLongsword);
            inv.RecalculateStats();
            return character;
        }

        public static void ResetActions(CharacterController character)
        {
            if (character == null)
                return;

            character.Actions.Reset();
        }

        /// <summary>
        /// Destroys each object, first taking a creature (a CharacterController, or a GameObject or component that carries
        /// one) out of the grid cells it occupies (<see cref="ReleaseFromGrid"/>, TST-058).
        /// </summary>
        public static void Cleanup(params Object[] objects)
        {
            if (objects == null)
                return;

            for (int i = 0; i < objects.Length; i++)
            {
                if (objects[i] == null)
                    continue;
                ReleaseFromGrid(objects[i]);
                Object.DestroyImmediate(objects[i]);
            }
        }

        /// <summary>
        /// Takes the creature on <paramref name="o"/> (a CharacterController, or a GameObject or component that carries one)
        /// out of every cell of the grids it can occupy (<c>GameManager.Instance.Grid</c> and <c>SquareGrid.Instance</c>,
        /// the two <c>CharacterController.Init</c> may place it in). Call it before destroying a test creature:
        /// <c>CharacterController.OnDestroy</c> does not vacate its cells, so a destroyed occupant would keep them
        /// occupied and a later suite's creature <c>Init</c> there would never be added to the cell (TST-058).
        /// The game's own despawns vacate their cells; this is test cleanup only.
        /// </summary>
        public static void ReleaseFromGrid(Object o)
        {
            if (o == null)
                return;
            CharacterController creature = o as CharacterController;
            if (creature == null)
            {
                if (o is GameObject go)
                    creature = go.GetComponent<CharacterController>();
                else if (o is Component comp)
                    creature = comp.GetComponent<CharacterController>();
            }
            if (creature == null)
                return;

            GameManager gm = GameManager.Instance;
            SquareGrid gmGrid = gm != null ? gm.Grid : null;
            if (gmGrid != null)
                gmGrid.ClearCreatureOccupancy(creature);
            SquareGrid sceneGrid = SquareGrid.Instance;
            if (sceneGrid != null && sceneGrid != gmGrid)
                sceneGrid.ClearCreatureOccupancy(creature);
        }

        /// <summary>
        /// Runs <paramref name="body"/> with a zone of its kind in play over the squares <paramref name="x0"/>..<paramref name="x1"/>,
        /// <paramref name="y0"/>..<paramref name="y1"/>, and takes the zone away again. <paramref name="spellLevel"/>: its cast's level (0: the listed one).
        /// </summary>
        public static void InZone<T>(int x0, int x1, int y0, int y1, System.Action body, int spellLevel = 0) where T : PersistentAreaEffect
        {
            T zone = new GameObject("TestZone_" + typeof(T).Name).AddComponent<T>();
            zone.CastSpellLevel = spellLevel;
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    zone.AffectedCells.Add(new Vector2Int(x, y));
            AreaEffectManager.Instance.RegisterAreaEffect(zone);
            DarknessAreaEffect.InvalidateVisionCache();
            try { body(); }
            finally
            {
                AreaEffectManager.Instance.UnregisterAreaEffect(zone);
                Object.DestroyImmediate(zone.gameObject);
                DarknessAreaEffect.InvalidateVisionCache();
            }
        }

        /// <summary>
        /// Runs <paramref name="body"/> on a battlefield of <paramref name="ambient"/> light with <paramref name="sources"/> in it,
        /// then makes it bright again (batch 17 step 5).
        /// </summary>
        public static void InLight(LightLevel ambient, System.Action body, params LightSource[] sources)
        {
            LightField.Clear();
            LightField.Ambient = ambient;
            foreach (LightSource source in sources)
                LightField.Add(source);
            try { body(); }
            finally { LightField.Clear(); }
        }

        /// <summary>Takes each creature out of its grid cells (<see cref="ReleaseFromGrid"/>), then destroys its GameObject (TST-058).</summary>
        public static void DestroyCharacters(params CharacterController[] creatures)
        {
            if (creatures == null)
                return;
            foreach (CharacterController c in creatures)
            {
                if (c == null)
                    continue;
                ReleaseFromGrid(c);
                Object.DestroyImmediate(c.gameObject);
            }
        }
    }
}
