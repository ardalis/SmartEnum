using Microsoft.AspNetCore.Mvc.ModelBinding;
using System;
using System.Reflection;
using System.Threading.Tasks;

namespace Ardalis.SmartEnum.ModelBinding
{
    public class SmartEnumModelBinder : IModelBinder
    {
        public Task BindModelAsync(ModelBindingContext bindingContext)
        {
            if (bindingContext == null)
                throw new ArgumentNullException(nameof(bindingContext));

            Type modelType = bindingContext.ModelMetadata.ModelType;

            if (!TypeUtil.IsDerived(modelType, typeof(SmartEnum<,>)))
                throw new ArgumentException($"{modelType} is not a SmartEnum");

            string propertyName = bindingContext.ModelName;
            ValueProviderResult valueProviderResult = bindingContext.ValueProvider.GetValue(propertyName);
            if (valueProviderResult == ValueProviderResult.None)
                return Task.CompletedTask;

            bindingContext.ModelState.SetModelValue(propertyName, valueProviderResult);

            string enumKeyName = valueProviderResult.FirstValue;

            if (string.IsNullOrEmpty(enumKeyName))
                return Task.CompletedTask;

            // Create smart enum instance from enum key name by calling the TryFromName static method on the SmartEnum Class
            Type baseSmartEnumType = TypeUtil.GetTypeFromGenericType(modelType, typeof(SmartEnum<,>));
            foreach (MethodInfo methodInfo in baseSmartEnumType.GetMethods())
            {
                if (methodInfo.Name == "TryFromName")
                {
                    ParameterInfo[] methodsParams = methodInfo.GetParameters();
                    if (methodsParams.Length == 3 &&
                        methodsParams[0].ParameterType == typeof(string) &&
                        methodsParams[1].ParameterType == typeof(bool) &&
                        methodsParams[2].IsOut)
                    {
                        var args = new object[] { enumKeyName, true, null };
                        if ((bool)methodInfo.Invoke(null, args))
                        {
                            bindingContext.Result = ModelBindingResult.Success(args[2]);
                        }
                        else
                        {
                            var messageProvider = bindingContext.ModelMetadata.ModelBindingMessageProvider;
                            string errorMessage;
                            if (messageProvider != null)
                            {
                                string displayName = bindingContext.ModelMetadata.DisplayName ?? propertyName;
                                errorMessage = string.IsNullOrEmpty(displayName)
                                    ? messageProvider.NonPropertyAttemptedValueIsInvalidAccessor(enumKeyName)
                                    : messageProvider.AttemptedValueIsInvalidAccessor(enumKeyName, displayName);
                            }
                            else
                            {
                                errorMessage = string.IsNullOrEmpty(propertyName)
                                    ? $"The value '{enumKeyName}' is not valid."
                                    : $"The value '{enumKeyName}' is not valid for {propertyName}.";
                            }

                            bindingContext.ModelState.TryAddModelError(propertyName, errorMessage);
                        }

                        return Task.CompletedTask;
                    }
                }
            }
            bindingContext.ModelState.TryAddModelError(propertyName, $"unable to call TryFromName on the SmartEnum of type {modelType}");
            return Task.CompletedTask;
        }
    }
}
