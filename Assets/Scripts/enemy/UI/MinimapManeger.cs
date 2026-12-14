using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Jobs;
using UnityEngine.UI;

public class MinimapManager : MonoBehaviour
{
    [System.Serializable]
    public class MinimapSource
    {
        public EnemyGenerator generator;
        public GameObject iconPrefab;
    }

    private class SourceIcons
    {
        public MinimapIconMesh iconMesh;
        public TransformAccessArray transforms;
        public readonly List<GameObject> targets = new();
        public readonly List<int> seenStamps = new();
        public readonly List<Color32> iconColors = new();
        public readonly Dictionary<GameObject, int> indices = new();
    }

    [SerializeField] private List<MinimapSource> sources = new();

    [SerializeField] private Transform player;
    [SerializeField] private RectTransform iconParent;
    [SerializeField] private RectTransform playerIcon;

    [SerializeField] private float displayRange = 20f;
    [SerializeField] private float minimapRadius = 100f;
    [SerializeField] private Color exEnemyIconColor = new Color(1f, 0.65f, 0.05f, 1f);


    [SerializeField] private Color bossIconColor = new Color(1f, 0.25f, 0.45f, 1f);
    [SerializeField, Min(1f)] private float bossIconSize = 15f;

    private SourceIcons[] sourceIcons;
    private SourceIcons bossIcons;

    private int currentStamp;


    private void Start()
    {
        sourceIcons = new SourceIcons[sources.Count];

        for (int i = 0; i < sources.Count; i++)
        {
            if (sources[i].iconPrefab != null)
            {
                sourceIcons[i] = new SourceIcons
                {
                    iconMesh = CreateIconMesh(sources[i].iconPrefab),
                    transforms = new TransformAccessArray(64)
                };
            }
        }

        var bossIconMesh = CreateIconMesh("Boss Minimap Icons");
        bossIconMesh.SetupDiamond(bossIconColor, bossIconSize);
        bossIcons = new SourceIcons
        {
            iconMesh = bossIconMesh,
            transforms = new TransformAccessArray(4)
        };
    }


    private void OnDestroy()
    {
        if (bossIcons != null && bossIcons.transforms.isCreated)
            bossIcons.transforms.Dispose();

        if (sourceIcons == null)
        {
            return;
        }

        foreach (SourceIcons icons in sourceIcons)
        {
            if (icons != null && icons.transforms.isCreated)
            {
                icons.transforms.Dispose();
            }
        }
    }


    private void Update()
    {
        currentStamp++;

        UpdateTargetIcons();
        UpdatePlayerIcon();
    }


    private void UpdateTargetIcons()
    {
        Vector3 playerPosition = player.position;

        for (int s = 0; s < sources.Count; s++)
        {
            SourceIcons icons = sourceIcons[s];

            if (icons == null)
            {
                continue;
            }

            CollectTargets(icons, sources[s].generator);
            UpdateIcons(icons, playerPosition);
        }

        foreach (var boss in BossCombatController.ActiveBosses)
        {
            if (boss == null || boss.Health == null || boss.Health.IsDead) continue;
            if (bossIcons.indices.TryGetValue(boss.gameObject, out int index))
                bossIcons.seenStamps[index] = currentStamp;
            else
                AddTarget(bossIcons, boss.gameObject, bossIconColor);
        }
        UpdateIcons(bossIcons, playerPosition);
    }

    private void UpdateIcons(SourceIcons icons, Vector3 playerPosition)
    {
        RemoveUnseenTargets(icons);
        MinimapIconMesh iconMesh = icons.iconMesh;
        int count = icons.transforms.length;
        var vertices = iconMesh.PrepareVertices(count, icons.iconColors);
        if (count > 0)
        {
            var job = new IconVertexJob
            {
                playerPosition = playerPosition,
                displayRange = displayRange,
                minimapRadius = minimapRadius,
                cornerMin = iconMesh.CornerMin,
                cornerMax = iconMesh.CornerMax,
                diamond = iconMesh.Diamond,
                maxIcons = MinimapIconMesh.MaxIcons,
                vertices = vertices
            };
            job.ScheduleReadOnly(icons.transforms, 64).Complete();
        }
        iconMesh.ApplyIcons();
    }

    private void CollectTargets(SourceIcons icons, EnemyGenerator generator)
    {
        if (generator == null)
        {
            return;
        }

        IReadOnlyList<GameObject> targets = generator.ActiveEnemies;

        for (int i = 0; i < targets.Count; i++)
        {
            GameObject target = targets[i];

            if (target == null)
            {
                continue;
            }

            if (icons.indices.TryGetValue(target, out int index))
            {
                icons.seenStamps[index] = currentStamp;
                continue;
            }

            bool hasBrain = target.TryGetComponent(out EnemyBrain brain);
            if (hasBrain && brain.BossCombat != null) continue;

            bool isExEnemy = hasBrain && brain.Config != null && brain.Config.IsExEnemy;
            AddTarget(icons, target, isExEnemy ? exEnemyIconColor : icons.iconMesh.color);
        }
    }


    private void AddTarget(SourceIcons icons, GameObject target, Color32 color)
    {
        icons.indices.Add(target, icons.targets.Count);
        icons.targets.Add(target);
        icons.seenStamps.Add(currentStamp);
        icons.iconColors.Add(color);
        icons.transforms.Add(target.transform);
    }


    private void RemoveUnseenTargets(SourceIcons icons)
    {
        for (int i = icons.targets.Count - 1; i >= 0; i--)
        {
            if (icons.seenStamps[i] == currentStamp)
            {
                continue;
            }

            int last = icons.targets.Count - 1;

            icons.indices.Remove(icons.targets[i]);
            icons.transforms.RemoveAtSwapBack(i);

            if (i != last)
            {
                icons.targets[i] = icons.targets[last];
                icons.seenStamps[i] = icons.seenStamps[last];
                icons.iconColors[i] = icons.iconColors[last];
                icons.indices[icons.targets[i]] = i;
            }

            icons.targets.RemoveAt(last);
            icons.seenStamps.RemoveAt(last);
            icons.iconColors.RemoveAt(last);
        }
    }


    private MinimapIconMesh CreateIconMesh(GameObject prefab)
    {
        RectTransform prefabRect = prefab.GetComponent<RectTransform>();

        var iconMesh = CreateIconMesh(prefab.name);
        iconMesh.rectTransform.anchorMin = prefabRect.anchorMin;
        iconMesh.rectTransform.anchorMax = prefabRect.anchorMax;
        iconMesh.Setup(prefab.GetComponent<Image>(), prefabRect);
        return iconMesh;
    }

    private MinimapIconMesh CreateIconMesh(string meshName)
    {
        GameObject meshObj = new GameObject(meshName, typeof(RectTransform));
        meshObj.layer = iconParent.gameObject.layer;

        RectTransform meshRect = (RectTransform)meshObj.transform;
        meshRect.SetParent(iconParent, false);
        meshRect.anchorMin = meshRect.anchorMax = new Vector2(0.5f, 0.5f);
        meshRect.anchoredPosition = Vector2.zero;
        meshRect.sizeDelta = Vector2.zero;

        return meshObj.AddComponent<MinimapIconMesh>();
    }


    [BurstCompile]
    private struct IconVertexJob : IJobParallelForTransform
    {
        public Vector3 playerPosition;
        public float displayRange;
        public float minimapRadius;
        public Vector2 cornerMin;
        public Vector2 cornerMax;
        public bool diamond;
        public int maxIcons;

        [WriteOnly, NativeDisableParallelForRestriction]
        public NativeArray<Vector3> vertices;

        /// <summary>
        /// Iconのミニマップ上の位置を更新
        /// </summary>
        public void Execute(int index, TransformAccess transform)
        {
            if (index >= maxIcons)
            {
                return;
            }

            Vector3 position = transform.position;

            float x = (position.x - playerPosition.x) / displayRange * minimapRadius;
            float y = (position.z - playerPosition.z) / displayRange * minimapRadius;

            float sqrMagnitude = x * x + y * y;

            if (sqrMagnitude > minimapRadius * minimapRadius)
            {
                float magnitude = math.sqrt(sqrMagnitude);

                x = x / magnitude * minimapRadius;
                y = y / magnitude * minimapRadius;
            }
            if (diamond)
            {
                int first = index * 4;
                vertices[first] = new Vector3(x + cornerMin.x, y, 0f);
                vertices[first + 1] = new Vector3(x, y + cornerMax.y, 0f);
                vertices[first + 2] = new Vector3(x + cornerMax.x, y, 0f);
                vertices[first + 3] = new Vector3(x, y + cornerMin.y, 0f);
                return;
            }



            // アイコン上方向をPlayerへ向ける
            float cos = 1f;
            float sin = 0f;

            float sqrDistance = x * x + y * y;

            if (sqrDistance > 0.001f)
            {
                float distance = math.sqrt(sqrDistance);

                cos = -y / distance;
                sin = x / distance;
            }

            int v = index * 4;

            vertices[v] = Corner(x, y, cos, sin, cornerMin.x, cornerMin.y);
            vertices[v + 1] = Corner(x, y, cos, sin, cornerMin.x, cornerMax.y);
            vertices[v + 2] = Corner(x, y, cos, sin, cornerMax.x, cornerMax.y);
            vertices[v + 3] = Corner(x, y, cos, sin, cornerMax.x, cornerMin.y);
        }


        private static Vector3 Corner(float x, float y, float cos, float sin, float cornerX, float cornerY)
        {
            return new Vector3(
                x + cornerX * cos - cornerY * sin,
                y + cornerX * sin + cornerY * cos,
                0f
            );
        }
    }



    /// <summary>
    /// PlayerIconだけ実際のPlayer方向に合わせる
    /// </summary>
    private void UpdatePlayerIcon()
    {
        Vector3 forward = player.forward;

        forward.y = 0f;

        if (forward.sqrMagnitude < 0.001f)
            return;

        forward.Normalize();

        float angle =
            Vector3.SignedAngle(
                Vector3.forward,
                forward,
                Vector3.up
            );

        playerIcon.localRotation =
            Quaternion.Euler(
                0f,
                0f,
                -angle
            );
    }
}