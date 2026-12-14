
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SaveWaterEG
{
    [Serializable]
    public class CharacterSaveData
    {
        public int role;
        public int[] stars = new int[GameData.MaxLevels];
    }

    [Serializable]
    public class GameProgressDatabase
    {
        public List<CharacterSaveData> characters =
            new List<CharacterSaveData>();
    }

    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        public const int RoleCount = 4;

        const string PrefsKey = "Droppy_ProgressDB_v1";
        const string DbFileName = "droppy_progress_db.json";

        [Header("State")]
        public int selectedCharacter = -1;
        public int currentLevel = 1;
        public int[] stars = new int[GameData.MaxLevels];

        GameProgressDatabase _db;

        public static readonly string[] CharacterNames =
        {
            "الفني",
            "الكيميائي",
            "محصل المياه",
            "مهندس المياه"
        };

        public static readonly string[] CharacterIcons =
        {
            "🔧", "🧪", "💧", "📐"
        };

        public static readonly string[] CharacterBlurbs =
        {
            "بيصلح أي عطل بسرعة ويعرف كل عدد الشغل.",
            "بيفهم تركيبة المياه وبيحلل أي تلوث.",
            "بيجمع عدادات المياه وبيحسب الهدر بدقة.",
            "بيصمم شبكات المياه ويحل المشاكل الكبيرة."
        };

        public const int SceneLoading = 0;
        public const int SceneMenu = 1;
        public const int SceneGame = 2;

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (I == null)
            {
                var go = new GameObject("GameManager");
                go.AddComponent<GameManager>();
            }
        }

        void Awake()
        {
            if (I != null && I != this)
            {
                Destroy(gameObject);
                return;
            }

            I = this;
            DontDestroyOnLoad(gameObject);

            LoadDatabase();
        }

        static string DbPath =>
            Path.Combine(Application.persistentDataPath, DbFileName);

        void LoadDatabase()
        {
            string json = null;

            try
            {
                if (File.Exists(DbPath))
                    json = File.ReadAllText(DbPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    "[SaveWaterEG] DB file read fallback to PlayerPrefs: "
                    + e.Message);
            }

            if (string.IsNullOrEmpty(json) &&
                PlayerPrefs.HasKey(PrefsKey))
            {
                json = PlayerPrefs.GetString(PrefsKey, "");
            }

            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    _db = JsonUtility.FromJson<GameProgressDatabase>(json);
                }
                catch
                {
                    _db = null;
                }
            }

            if (_db == null)
                _db = new GameProgressDatabase();

            if (_db.characters == null)
                _db.characters = new List<CharacterSaveData>();

            for (int r = 0; r < RoleCount; r++)
                EnsureRoleRecord(r);

            SyncActiveStars();
        }

        void SaveDatabase()
        {
            if (_db == null)
                return;

            string json = JsonUtility.ToJson(_db, true);

            PlayerPrefs.SetString(PrefsKey, json);
            PlayerPrefs.Save();

            try
            {
                string dir = Path.GetDirectoryName(DbPath);

                if (!string.IsNullOrEmpty(dir) &&
                    !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(DbPath, json);
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    "[SaveWaterEG] DB file write skipped: " + e.Message);
            }
        }

        CharacterSaveData EnsureRoleRecord(int role)
        {
            role = Mathf.Clamp(role, 0, RoleCount - 1);

            CharacterSaveData found = null;

            for (int i = 0; i < _db.characters.Count; i++)
            {
                if (_db.characters[i] != null &&
                    _db.characters[i].role == role)
                {
                    found = _db.characters[i];
                    break;
                }
            }

            if (found == null)
            {
                found = new CharacterSaveData
                {
                    role = role,
                    stars = new int[GameData.MaxLevels]
                };

                _db.characters.Add(found);
            }

            if (found.stars == null ||
                found.stars.Length != GameData.MaxLevels)
            {
                var resized = new int[GameData.MaxLevels];

                if (found.stars != null)
                {
                    Array.Copy(
                        found.stars,
                        resized,
                        Mathf.Min(
                            found.stars.Length,
                            GameData.MaxLevels));
                }

                found.stars = resized;
            }

            return found;
        }

        void SyncActiveStars()
        {
            if (_db == null)
                LoadDatabase();

            if (selectedCharacter >= 0 &&
                selectedCharacter < RoleCount)
            {
                stars = EnsureRoleRecord(selectedCharacter).stars;
            }
            else
            {
                stars = new int[GameData.MaxLevels];
            }
        }

        public void SelectCharacter(int index)
        {
            selectedCharacter = index;
            SyncActiveStars();
        }

        public int GetStars(int role, int levelIndex)
        {
            if (_db == null)
                LoadDatabase();

            if (role < 0 || role >= RoleCount ||
                levelIndex < 1 ||
                levelIndex > GameData.MaxLevels)
            {
                return 0;
            }

            return EnsureRoleRecord(role).stars[levelIndex - 1];
        }

        public int GetCompletedLevels(int role)
        {
            if (role < 0 || role >= RoleCount)
                return 0;

            int done = 0;

            while (done < GameData.MaxLevels &&
                   GetStars(role, done + 1) > 0)
            {
                done++;
            }

            return done;
        }

        public int GetTotalStars(int role)
        {
            if (_db == null)
                LoadDatabase();

            if (role < 0 || role >= RoleCount)
                return 0;

            var rec = EnsureRoleRecord(role);

            int s = 0;

            for (int i = 0; i < rec.stars.Length; i++)
                s += rec.stars[i];

            return s;
        }

        public static void LoadSceneSmart(int index, string scenePath)
        {
#if UNITY_EDITOR
            if (SceneManager.sceneCountInBuildSettings <= index)
            {
                UnityEditor.SceneManagement.EditorSceneManager
                    .LoadSceneInPlayMode(
                        scenePath,
                        new LoadSceneParameters(LoadSceneMode.Single));

                return;
            }
#endif

            SceneManager.LoadScene(index);
        }

        public void StartGame()
        {
            if (selectedCharacter < 0)
                SelectCharacter(0);

            currentLevel = 1;

            LoadSceneSmart(
                SceneGame,
                "Assets/Scenes/Game.unity");
        }

        public void CompleteLevel(int levelIndex, int earnedStars)
        {
            if (_db == null)
                LoadDatabase();

            int role = Mathf.Clamp(
                selectedCharacter, 0, RoleCount - 1);

            if (levelIndex >= 1 &&
                levelIndex <= GameData.MaxLevels)
            {
                var rec = EnsureRoleRecord(role);

                rec.stars[levelIndex - 1] = Mathf.Max(
                    rec.stars[levelIndex - 1],
                    earnedStars);

                stars = rec.stars;

                SaveDatabase();
            }
        }

        public int TotalStars()
        {
            return GetTotalStars(
                Mathf.Max(0, selectedCharacter));
        }

        // Reset one character's progress.
        public void ResetCharacterProgress(int role)
        {
            if (_db == null)
                LoadDatabase();

            var rec = EnsureRoleRecord(role);

            Array.Clear(
                rec.stars,
                0,
                rec.stars.Length);

            SyncActiveStars();
            SaveDatabase();

            Debug.Log(
                "Progress reset for character: " + role);
        }

        // Reset all characters' progress.
        public void ResetAllProgress()
        {
            if (_db == null)
                LoadDatabase();

            for (int r = 0; r < RoleCount; r++)
            {
                var rec = EnsureRoleRecord(r);

                Array.Clear(
                    rec.stars,
                    0,
                    rec.stars.Length);
            }

            currentLevel = 1;

            SyncActiveStars();
            SaveDatabase();

            Debug.Log(
                "[SaveWaterEG] All characters and levels reset!");
        }

        public void NextLevelOrMenu()
        {
            if (currentLevel >= GameData.MaxLevels)
            {
                GoToMenu();
            }
            else
            {
                currentLevel++;

                LoadSceneSmart(
                    SceneGame,
                    "Assets/Scenes/Game.unity");
            }
        }

        public void GoToMenu()
        {
            LoadSceneSmart(
                SceneMenu,
                "Assets/Scenes/MainMenu.unity");
        }

        // Inspector reset button.
        [ContextMenu("Reset All Progress")]
        public void ResetProgressFromInspector()
        {
            ResetAllProgress();

            Debug.Log(
                "All levels progress has been reset!");
        }
    }
}
