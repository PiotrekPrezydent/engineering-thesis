using Dara.BuildingBlocks.Domain.Entities;

namespace Dara.BuildingBlocks.Infrastructure.Common.Extensions;

public static class EntityTypeBuilderExtensions
{
    extension<T>(T) where T : Entity
    {
        public static string DbTableName => typeof(T).Name + "s";
    }
}
