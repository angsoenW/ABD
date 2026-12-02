using UnityEngine;
using UnityEngine.UI;

// MainMenu only. Put on the level-button container (the one with the GridLayoutGroup).
// Keeps every level button in ONE centred row and sizes them to fit the available width, so the row
// never wraps or clips whatever the window shape is. Buttons keep their designed proportions: each
// button's "Visual" is scaled uniformly (MenuButtonFX.baseScale), so the number and caption shrink with it.
[RequireComponent(typeof(GridLayoutGroup))]
public class MenuLevelRowFitter : MonoBehaviour
{
    public Vector2 designCell = new Vector2(208f, 188f);   // size the button prefab was designed at
    public float designSpacing = 28f;
    [Range(0.2f, 1f)] public float maxScale = 0.72f;       // never bigger than this fraction of the design size

    GridLayoutGroup grid;
    RectTransform rt;
    float lastWidth = -1f;
    int lastCount = -1;

    void Awake()
    {
        grid = GetComponent<GridLayoutGroup>();
        rt = (RectTransform)transform;
    }

    void LateUpdate()
    {
        int n = transform.childCount;
        if (n == 0) return;
        float width = rt.rect.width;
        if (Mathf.Approximately(width, lastWidth) && n == lastCount) return;
        lastWidth = width; lastCount = n;

        // one row: width = scale * (n * cell + (n - 1) * spacing)
        float full = n * designCell.x + (n - 1) * designSpacing;
        float scale = Mathf.Clamp(width / full, 0.2f, maxScale);

        grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
        grid.constraintCount = 1;
        grid.childAlignment = TextAnchor.MiddleCenter;
        grid.cellSize = designCell * scale;
        grid.spacing = new Vector2(designSpacing * scale, 0f);

        foreach (Transform c in transform)
        {
            var fx = c.GetComponent<MenuButtonFX>();
            if (fx != null) fx.baseScale = scale;
        }
    }
}
