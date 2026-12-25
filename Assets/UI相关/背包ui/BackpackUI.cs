using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class BackpackUI : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private CanvasGroup panel;
    [SerializeField] private RectTransform grid;
    [SerializeField] private RectTransform highlight;
    [SerializeField] private GameObject talismanDetails;
    [SerializeField] private GameObject emptyDetails;

    // The source grid has a separate relic column, then four inventory columns.
    private const int Rows = 5;
    private const int Columns = 5;
    private const int TalismanColumn = 1;
    private const float SlotSize = 227f;
    private const float RelicGap = 453f;
    private const float ColumnStep = 234f;
    private const float RowStep = 239f;
    private const float FadeSeconds = 0.12f;

    private int column;
    private int row;

    public bool IsOpen => panel && panel.gameObject.activeSelf;

    private void Awake()
    {
        if (!panel || !grid || !highlight || !talismanDetails || !emptyDetails)
        {
            enabled = false;
            return;
        }
        Close();
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.bKey.wasPressedThisFrame)
        {
            if (IsOpen) Close();
            else Open();
        }

        if (!IsOpen) return;
        panel.alpha = Mathf.MoveTowards(panel.alpha, 1f, Time.unscaledDeltaTime / FadeSeconds);
        if (keyboard == null) return;
        if (keyboard.escapeKey.wasPressedThisFrame) Close();
        else if (keyboard.leftArrowKey.wasPressedThisFrame) SelectSlot(column - 1, row);
        else if (keyboard.rightArrowKey.wasPressedThisFrame) SelectSlot(column + 1, row);
        else if (keyboard.upArrowKey.wasPressedThisFrame) SelectSlot(column, row - 1);
        else if (keyboard.downArrowKey.wasPressedThisFrame) SelectSlot(column, row + 1);
    }

    public void Open()
    {
        if (!isActiveAndEnabled || IsOpen) return;
        SelectSlot(TalismanColumn, 0);
        panel.alpha = 0;
        panel.gameObject.SetActive(true);
    }

    public void Close()
    {
        if (panel) panel.gameObject.SetActive(false);
    }

    private static Vector2 SlotCenter(int x, int y)
    {
        float left = x == 0 ? 0 : RelicGap + (x - 1) * ColumnStep;
        return new Vector2(left + SlotSize / 2, -y * RowStep - SlotSize / 2);
    }

    public void SelectSlot(int x, int y)
    {
        if (x < 0 || x >= Columns || y < 0 || y >= Rows) return;
        column = x;
        row = y;
        highlight.anchoredPosition = SlotCenter(x, y);
        bool talisman = x == TalismanColumn && y == 0;
        talismanDetails.SetActive(talisman);
        emptyDetails.SetActive(!talisman);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!IsOpen || eventData.button != PointerEventData.InputButton.Left ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                grid, eventData.position, eventData.pressEventCamera, out Vector2 local)) return;

        Vector2 point = local - new Vector2(grid.rect.xMin, grid.rect.yMax);
        for (int y = 0; y < Rows; y++)
        for (int x = 0; x < Columns; x++)
        {
            Vector2 delta = point - SlotCenter(x, y);
            if (Mathf.Abs(delta.x) > SlotSize / 2 || Mathf.Abs(delta.y) > SlotSize / 2) continue;
            SelectSlot(x, y);
            return;
        }
    }
}
