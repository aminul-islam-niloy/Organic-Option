using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace OrganicOption.WebApi.Infrastructure;

/// <summary>
/// Binds enum values in query strings and routes the way the API writes them in JSON: snake_case ("crop_medicine"),
/// also PascalCase or the number. Generated clients send query enums as their JSON value. [Flags] enums keep the default
/// binder (numbers or comma-separated names).
/// </summary>
internal sealed class SnakeCaseEnumModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        var type = Nullable.GetUnderlyingType(context.Metadata.ModelType) ?? context.Metadata.ModelType;
        return type.IsEnum && !type.IsDefined(typeof(FlagsAttribute), false) ? new SnakeCaseEnumModelBinder(type) : null;
    }
}

internal sealed class SnakeCaseEnumModelBinder : IModelBinder
{
    private readonly Type _enumType;
    public SnakeCaseEnumModelBinder(Type enumType) => _enumType = enumType;

    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var value = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (value == ValueProviderResult.None) return Task.CompletedTask;

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, value);
        var text = value.FirstValue?.Trim();
        if (string.IsNullOrEmpty(text)) return Task.CompletedTask; // stays null / default

        if (Enum.TryParse(_enumType, text.Replace("_", string.Empty), ignoreCase: true, out var parsed) && Enum.IsDefined(_enumType, parsed!))
            bindingContext.Result = ModelBindingResult.Success(parsed);
        else
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, $"'{text}' is not a valid value.");
        return Task.CompletedTask;
    }
}
