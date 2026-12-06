using System;
using System.Collections.Generic;
using Aethervale.Core;
using UnityEngine;

namespace Aethervale.Production
{
    /// <summary>
    /// Struktur data resep pengolahan: bahan input (dari Silo/Barn), durasi proses (detik),
    /// output produk ke Barn, dan XP yang diperoleh saat pengambilan.
    /// </summary>
    [Serializable]
    public class RecipeData
    {
        public string recipeId;
        public string displayName;
        public string buildingId;
        public string outputItemId;
        public int outputQuantity = 1;
        public int craftTimeSeconds = 60;
        public int xpReward = 10;
        public int unlockCitadelLevel = 1;
        public List<ItemAmount> ingredients = new List<ItemAmount>();

        public static RecipeData FromDefinition(RecipeDefinition def)
        {
            if (def == null)
            {
                return null;
            }

            RecipeData data = new RecipeData
            {
                recipeId = def.id,
                displayName = string.IsNullOrEmpty(def.name) ? def.id : def.name,
                buildingId = def.buildingId,
                outputItemId = def.outputItemId,
                outputQuantity = Mathf.Max(1, def.outputQuantity),
                craftTimeSeconds = Mathf.Max(1, def.craftTimeSeconds),
                xpReward = Mathf.Max(0, def.xpReward),
                unlockCitadelLevel = Mathf.Max(1, def.unlockCitadelLevel),
                ingredients = new List<ItemAmount>()
            };

            if (def.ingredients != null)
            {
                for (int i = 0; i < def.ingredients.Length; i++)
                {
                    if (!string.IsNullOrEmpty(def.ingredients[i].itemId) && def.ingredients[i].quantity > 0)
                    {
                        data.ingredients.Add(def.ingredients[i]);
                    }
                }
            }

            return data;
        }
    }

    /// <summary>
    /// Opsional: ScriptableObject pembungkus RecipeData bagi desainer yang ingin membuat
    /// atau menimpa resep langsung dari Unity Editor (Create -> Aethervale -> Production -> Recipe Asset).
    /// </summary>
    [CreateAssetMenu(fileName = "NewRecipeAsset", menuName = "Aethervale/Production/Recipe Asset")]
    public class RecipeAsset : ScriptableObject
    {
        public RecipeData recipe = new RecipeData();
    }

    /// <summary>
    /// Katalog loader resep dari economy_data.json (via EconomyDatabase) beserta dukungan
    /// pendaftaran resep kustom ScriptableObject.
    /// </summary>
    public static class RecipeCatalog
    {
        private static bool _initialized;
        private static readonly Dictionary<string, RecipeData> RecipesById = new Dictionary<string, RecipeData>();
        private static readonly Dictionary<string, List<RecipeData>> RecipesByBuilding = new Dictionary<string, List<RecipeData>>();
        private static readonly List<RecipeData> AllRecipesList = new List<RecipeData>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _initialized = false;
            RecipesById.Clear();
            RecipesByBuilding.Clear();
            AllRecipesList.Clear();
        }

        public static void EnsureLoaded()
        {
            if (_initialized)
            {
                return;
            }

            ReloadFromDatabase();
        }

        public static void ReloadFromDatabase()
        {
            RecipesById.Clear();
            RecipesByBuilding.Clear();
            AllRecipesList.Clear();
            _initialized = true;

            EconomyDatabase db = EconomyDatabase.Instance;
            if (db == null || !db.IsLoaded || db.Root.recipes == null)
            {
                Debug.LogWarning("[RecipeCatalog] Tidak ada resep yang dapat dimuat dari economy_data.json.");
                return;
            }

            for (int i = 0; i < db.Root.recipes.Length; i++)
            {
                RecipeData recipe = RecipeData.FromDefinition(db.Root.recipes[i]);
                if (recipe != null)
                {
                    RegisterRecipeInternal(recipe);
                }
            }
        }

        /// <summary>
        /// Mendaftarkan atau menimpa resep secara manual (mis. dari RecipeAsset ScriptableObject).
        /// </summary>
        public static void RegisterCustomRecipe(RecipeData recipe)
        {
            EnsureLoaded();
            if (recipe == null || string.IsNullOrEmpty(recipe.recipeId))
            {
                return;
            }

            RegisterRecipeInternal(recipe);
        }

        public static RecipeData GetRecipe(string recipeId)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(recipeId))
            {
                return null;
            }

            return RecipesById.TryGetValue(recipeId, out RecipeData recipe) ? recipe : null;
        }

        public static IReadOnlyList<RecipeData> GetRecipesForBuilding(string buildingId)
        {
            EnsureLoaded();
            if (!string.IsNullOrEmpty(buildingId) && RecipesByBuilding.TryGetValue(buildingId, out List<RecipeData> list))
            {
                return list;
            }

            return Array.Empty<RecipeData>();
        }

        public static IReadOnlyList<RecipeData> GetAllRecipes()
        {
            EnsureLoaded();
            return AllRecipesList;
        }

        private static void RegisterRecipeInternal(RecipeData recipe)
        {
            if (RecipesById.TryGetValue(recipe.recipeId, out RecipeData existing))
            {
                AllRecipesList.Remove(existing);
                if (!string.IsNullOrEmpty(existing.buildingId) &&
                    RecipesByBuilding.TryGetValue(existing.buildingId, out List<RecipeData> oldGroup))
                {
                    oldGroup.Remove(existing);
                }
            }

            RecipesById[recipe.recipeId] = recipe;
            AllRecipesList.Add(recipe);

            if (!string.IsNullOrEmpty(recipe.buildingId))
            {
                if (!RecipesByBuilding.TryGetValue(recipe.buildingId, out List<RecipeData> group))
                {
                    group = new List<RecipeData>();
                    RecipesByBuilding[recipe.buildingId] = group;
                }

                group.Add(recipe);
            }
        }
    }
}
