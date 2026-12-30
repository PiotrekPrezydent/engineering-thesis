using System.Reflection;
using Dara.BuildingBlocks.Infrastructure.Common.Types;

namespace Dara.BuildingBlocks.Infrastructure.Common.Extensions;

public static class ObjectExtensions
{
    extension<T>(T) where T : class
    {
        public static ITypeKey<T> AsTypeKey => ITypeKey<T>.Instance;

        public static Assembly ContainingAssembly => typeof(T).Assembly;
    }
}
