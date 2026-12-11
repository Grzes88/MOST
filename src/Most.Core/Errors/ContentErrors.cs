namespace Most.Core.Errors;

public static class ContentErrors
{
    public const string TypeInvalid = "content.type_invalid";
    public const string TitleRequired = "content.title_required";
    public const string TitleLength = "content.title_length";
    public const string SlugRequired = "content.slug_required";
    public const string SlugInvalid = "content.slug_invalid";
    public const string SlugTaken = "content.slug_taken";
    public const string SlugReserved = "content.slug_reserved";
    public const string SummaryRequired = "content.summary_required";
    public const string SummaryTooLong = "content.summary_too_long";
    public const string TagsTooMany = "content.tags_too_many";
    public const string TagInvalid = "content.tag_invalid";
    public const string TagDuplicate = "content.tag_duplicate";
    public const string SeoTitleTooLong = "content.seo_title_too_long";
    public const string SeoDescriptionTooLong = "content.seo_description_too_long";
    public const string CategoryRequired = "content.category_required";
    public const string CategoryInvalid = "content.category_invalid";

    public const string ServingsRequired = "content.servings_required";
    public const string ServingsInvalid = "content.servings_invalid";
    public const string PrepMinutesInvalid = "content.prep_minutes_invalid";
    public const string CookMinutesInvalid = "content.cook_minutes_invalid";
    public const string DifficultyInvalid = "content.difficulty_invalid";
    public const string TipTooLong = "content.tip_too_long";

    public const string IngredientsRequired = "content.ingredients_required";
    public const string IngredientsTooMany = "content.ingredients_too_many";
    public const string IngredientKeyDuplicate = "content.ingredient_key_duplicate";
    public const string IngredientNameLength = "content.ingredient_name_length";
    public const string IngredientQuantityInvalid = "content.ingredient_quantity_invalid";
    public const string IngredientUnitTooLong = "content.ingredient_unit_too_long";
    public const string IngredientNoteTooLong = "content.ingredient_note_too_long";
    public const string IngredientGroupTooLong = "content.ingredient_group_too_long";

    public const string StepsRequired = "content.steps_required";
    public const string StepsTooMany = "content.steps_too_many";
    public const string StepTextLength = "content.step_text_length";
    public const string StepTimerInvalid = "content.step_timer_invalid";
    public const string StepTimerLabelTooLong = "content.step_timer_label_too_long";
    public const string StepIngredientsTooMany = "content.step_ingredients_too_many";
    public const string StepIngredientUnknown = "content.step_ingredient_unknown";
    public const string StepIngredientDuplicate = "content.step_ingredient_duplicate";

    /// <summary>Publication refused; the response lists what is missing per field.</summary>
    public const string RecipeIncomplete = "content.recipe_incomplete";
    public const string PublishAtInPast = "content.publish_at_in_past";
    public const string PublishedEditRequiresPublish = "content.published_edit_requires_publish";
    public const string PublishedCannotBeDeleted = "content.published_cannot_be_deleted";
    public const string ConcurrencyConflict = "content.concurrency_conflict";
    public const string SortInvalid = "content.sort_invalid";

    public const string CategoryNameRequired = "content.category_name_required";
    public const string CategoryNameLength = "content.category_name_length";
    public const string CategoryInUse = "content.category_in_use";
    public const string CategoryOrderInvalid = "content.category_order_invalid";

    public const string MediaFileRequired = "content.media_file_required";
    public const string MediaTooLarge = "content.media_too_large";
    public const string MediaTypeUnsupported = "content.media_type_unsupported";
    public const string MediaTooManyPixels = "content.media_too_many_pixels";
    public const string MediaInvalid = "content.media_invalid";
    public const string MediaAltTextTooLong = "content.media_alt_text_too_long";
    public const string MediaInUse = "content.media_in_use";

    /// <summary>The cover image is not an image of this workspace.</summary>
    public const string CoverImageInvalid = "content.cover_image_invalid";
    public const string CoverImageRequired = "content.cover_image_required";
    public const string CoverImageAltTextRequired = "content.cover_image_alt_text_required";

    /// <summary>
    /// Delivery API: one answer for every reason (unknown, suspended or demo workspace, draft, scheduled, no such
    /// recipe), so a reader cannot tell them apart.
    /// </summary>
    public const string DeliveryNotFound = "content.delivery_not_found";
    public const string RelatedLimitInvalid = "content.related_limit_invalid";
}
