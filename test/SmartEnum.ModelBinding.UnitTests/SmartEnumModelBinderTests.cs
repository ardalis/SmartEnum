using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ardalis.SmartEnum;
using Ardalis.SmartEnum.ModelBinding;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Binders;
using Xunit;

namespace Ardalis.SmartEnum.ModelBinding.UnitTests
{
    public class SmartEnumModelBinderTests
    {
        private sealed class TestStatus : SmartEnum<TestStatus>
        {
            public static readonly TestStatus Paid = new TestStatus(nameof(Paid), 1);
            public static readonly TestStatus Pending = new TestStatus(nameof(Pending), 2);

            private TestStatus(string name, int value) : base(name, value)
            {
            }
        }

        private sealed class TestStringStatus : SmartEnum<TestStringStatus, string>
        {
            public static readonly TestStringStatus Active = new TestStringStatus(nameof(Active), "A");

            private TestStringStatus(string name, string value) : base(name, value)
            {
            }
        }

        private sealed class DictionaryValueProvider : IValueProvider
        {
            private readonly Dictionary<string, string> _values;

            public DictionaryValueProvider(Dictionary<string, string> values)
            {
                _values = values;
            }

            public bool ContainsPrefix(string prefix) => _values.ContainsKey(prefix);

            public ValueProviderResult GetValue(string key) =>
                _values.TryGetValue(key, out var value)
                    ? new ValueProviderResult(value)
                    : ValueProviderResult.None;
        }

        private static DefaultModelBindingContext CreateContext(
            Type modelType,
            string modelName,
            IValueProvider valueProvider)
        {
            var metadataProvider = new EmptyModelMetadataProvider();
            return new DefaultModelBindingContext
            {
                ModelMetadata = metadataProvider.GetMetadataForType(modelType),
                ModelName = modelName,
                ModelState = new ModelStateDictionary(),
                ValueProvider = valueProvider,
            };
        }

        private sealed class TestBinderProviderContext : ModelBinderProviderContext
        {
            public TestBinderProviderContext(ModelMetadata metadata)
            {
                Metadata = metadata;
                MetadataProvider = new EmptyModelMetadataProvider();
                BindingInfo = new BindingInfo();
            }

            public override BindingInfo BindingInfo { get; }

            public override ModelMetadata Metadata { get; }

            public override IModelMetadataProvider MetadataProvider { get; }

            public override IModelBinder CreateBinder(ModelMetadata metadata) =>
                throw new NotSupportedException();
        }

        [Theory]
        [InlineData("Paid")]
        [InlineData("paid")]
        public async Task BindModelAsync_WithValidName_SetsModelResult(string rawValue)
        {
            var binder = new SmartEnumModelBinder();
            var context = CreateContext(
                typeof(TestStatus),
                "status",
                new DictionaryValueProvider(new Dictionary<string, string> { ["status"] = rawValue }));

            await binder.BindModelAsync(context);

            context.Result.IsModelSet.Should().BeTrue();
            context.Result.Model.Should().BeSameAs(TestStatus.Paid);
            context.ModelState.ErrorCount.Should().Be(0);
        }

        [Fact]
        public async Task BindModelAsync_WithUnknownName_AddsModelStateErrorWithoutThrowing()
        {
            var binder = new SmartEnumModelBinder();
            var context = CreateContext(
                typeof(TestStatus),
                "status",
                new DictionaryValueProvider(new Dictionary<string, string> { ["status"] = "bogus" }));

            await binder.BindModelAsync(context);

            context.Result.IsModelSet.Should().BeFalse();
            context.ModelState.IsValid.Should().BeFalse();
            context.ModelState["status"].AttemptedValue.Should().Be("bogus");
            context.ModelState["status"].Errors.Should().ContainSingle()
                .Which.ErrorMessage.Should().Be("The value 'bogus' is not valid for status.");
        }

        [Fact]
        public async Task BindModelAsync_WithWhitespaceName_AddsModelStateErrorWithoutThrowing()
        {
            var binder = new SmartEnumModelBinder();
            var context = CreateContext(
                typeof(TestStatus),
                "status",
                new DictionaryValueProvider(new Dictionary<string, string> { ["status"] = "   " }));

            await binder.BindModelAsync(context);

            context.Result.IsModelSet.Should().BeFalse();
            context.ModelState.IsValid.Should().BeFalse();
            context.ModelState["status"].Errors.Should().ContainSingle();
        }

        [Fact]
        public async Task BindModelAsync_WithEmptyName_LeavesResultUnsetAndModelStateValid()
        {
            var binder = new SmartEnumModelBinder();
            var context = CreateContext(
                typeof(TestStatus),
                "status",
                new DictionaryValueProvider(new Dictionary<string, string> { ["status"] = string.Empty }));

            await binder.BindModelAsync(context);

            context.Result.IsModelSet.Should().BeFalse();
            context.ModelState.ErrorCount.Should().Be(0);
        }

        [Fact]
        public async Task BindModelAsync_WithMissingValue_LeavesResultUnsetAndModelStateValid()
        {
            var binder = new SmartEnumModelBinder();
            var context = CreateContext(
                typeof(TestStatus),
                "status",
                new DictionaryValueProvider(new Dictionary<string, string>()));

            await binder.BindModelAsync(context);

            context.Result.IsModelSet.Should().BeFalse();
            context.ModelState.ErrorCount.Should().Be(0);
        }

        [Fact]
        public async Task BindModelAsync_WithUnknownNameAndEmptyModelName_UsesNonPropertyErrorMessage()
        {
            var binder = new SmartEnumModelBinder();
            var context = CreateContext(
                typeof(TestStatus),
                string.Empty,
                new DictionaryValueProvider(new Dictionary<string, string> { [string.Empty] = "bogus" }));

            await binder.BindModelAsync(context);

            context.Result.IsModelSet.Should().BeFalse();
            context.ModelState.IsValid.Should().BeFalse();
            context.ModelState[string.Empty].Errors.Should().ContainSingle()
                .Which.ErrorMessage.Should().Be("The value 'bogus' is not valid.");
        }

        [Fact]
        public async Task BindModelAsync_WithStringBackedSmartEnum_HandlesValidAndUnknownNames()
        {
            var binder = new SmartEnumModelBinder();

            var validContext = CreateContext(
                typeof(TestStringStatus),
                "status",
                new DictionaryValueProvider(new Dictionary<string, string> { ["status"] = "active" }));
            await binder.BindModelAsync(validContext);

            validContext.Result.IsModelSet.Should().BeTrue();
            validContext.Result.Model.Should().BeSameAs(TestStringStatus.Active);
            validContext.ModelState.ErrorCount.Should().Be(0);

            var invalidContext = CreateContext(
                typeof(TestStringStatus),
                "status",
                new DictionaryValueProvider(new Dictionary<string, string> { ["status"] = "unknown" }));
            await binder.BindModelAsync(invalidContext);

            invalidContext.Result.IsModelSet.Should().BeFalse();
            invalidContext.ModelState.IsValid.Should().BeFalse();
            invalidContext.ModelState["status"].Errors.Should().ContainSingle()
                .Which.ErrorMessage.Should().Be("The value 'unknown' is not valid for status.");
        }

        [Fact]
        public async Task BindModelAsync_WithNonSmartEnumType_ThrowsArgumentException()
        {
            var binder = new SmartEnumModelBinder();
            var context = CreateContext(
                typeof(string),
                "status",
                new DictionaryValueProvider(new Dictionary<string, string> { ["status"] = "paid" }));

            Func<Task> act = () => binder.BindModelAsync(context);

            await act.Should().ThrowAsync<ArgumentException>();
        }

        [Fact]
        public async Task BindModelAsync_WithNullContext_ThrowsArgumentNullException()
        {
            var binder = new SmartEnumModelBinder();

            Func<Task> act = () => binder.BindModelAsync(null);

            await act.Should().ThrowAsync<ArgumentNullException>();
        }

        [Fact]
        public void BinderProvider_GetBinder_HandlesSmartEnumAndNonSmartEnumAndNullContext()
        {
            var provider = new SmartEnumBinderProvider();
            var metadataProvider = new EmptyModelMetadataProvider();

            var smartEnumBinder = provider.GetBinder(
                new TestBinderProviderContext(metadataProvider.GetMetadataForType(typeof(TestStatus))));
            smartEnumBinder.Should().BeOfType<BinderTypeModelBinder>();

            var stringBinder = provider.GetBinder(
                new TestBinderProviderContext(metadataProvider.GetMetadataForType(typeof(string))));
            stringBinder.Should().BeNull();

            Action act = () => provider.GetBinder(null);
            act.Should().Throw<ArgumentNullException>();
        }
    }
}
