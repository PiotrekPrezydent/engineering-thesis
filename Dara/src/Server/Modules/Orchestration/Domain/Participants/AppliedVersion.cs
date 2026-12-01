using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Orchestration.Domain.Participants;

// version of the last applied state of one installation, kept when its tools are gone
public record AppliedVersion(InstallationId InstallationId, int Version) : IValueObject;
