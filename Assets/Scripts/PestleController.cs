
using UnityEngine;
using UnityEngine.InputSystem;

public class PestleController : MonoBehaviour
{
    public Collider2D mortarCollider;
    public DragIngredient herb;
    public IngredientSelector[] otherIngredients;

    private Camera mainCamera;
    private SpriteRenderer spriteRenderer;
    private GrindIngredient herbGrind;
    private float originalZ;
    private Quaternion restAngle;

    public void ReplaceHerb(DragIngredient previous, DragIngredient replacement)
    {
        if (herb != previous)
            return;

        herb = replacement;
        herbGrind = replacement.GetComponent<GrindIngredient>();
    }

    void Start()
    {
        mainCamera = Camera.main;
        spriteRenderer = GetComponent<SpriteRenderer>();
        originalZ = transform.position.z;
        restAngle = transform.localRotation;

        if (herb != null)
            herbGrind = herb.GetComponent<GrindIngredient>();

        spriteRenderer.enabled = false;
    }

    void Update()
    {
        if (RecipeJournal.BlocksBrewingInput)
        {
            return;
        }
        spriteRenderer.enabled = false;

        if (Mouse.current == null ||
            mainCamera == null ||
            mortarCollider == null)
            return;

        Vector2 screen =
            Mouse.current.position.ReadValue();

        Vector3 world =
            mainCamera.ScreenToWorldPoint(
                new Vector3(
                    screen.x,
                    screen.y,
                    -mainCamera.transform.position.z
                )
            );

        if (!Mouse.current.leftButton.isPressed ||
            !mortarCollider.OverlapPoint(world))
            return;

        bool canGrind =
            herb != null &&
            herbGrind != null &&
            herb.IsInMortar &&
            !herbGrind.IsFinished;

        if (otherIngredients != null)
        {
            foreach (IngredientSelector item in otherIngredients)
            {
                if (item != null &&
                    item.processingType ==
                        IngredientSelector.ProcessingType.Grinding &&
                    item.IsSelected &&
                    !item.IsGround)
                {
                    canGrind = true;
                    break;
                }
            }
        }

        if (!canGrind && herb && herb.ingredientManager && herb.ingredientManager.DiscardBin)
            canGrind = herb.ingredientManager.DiscardBin.HasExtraGrindingHerb;

        if (!canGrind)
            return;

        var lean = Mathf.Clamp((world.x - mortarCollider.bounds.center.x) / mortarCollider.bounds.extents.x, -1f, 1f);
        transform.localRotation = Quaternion.Slerp(transform.localRotation,
            restAngle * Quaternion.Euler(0, 0, -lean * 13f), 1f - Mathf.Exp(-Time.deltaTime * 19f));
        spriteRenderer.enabled = true;

        transform.position = new Vector3(
            world.x,
            world.y,
            originalZ
        );
    }
}
