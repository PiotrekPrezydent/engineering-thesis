using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Groups.InternalCommands.HandOverGroup;

// internal, queued when the client of the owner was revoked
internal record HandOverGroupCommand(Guid GroupId, Guid RevokedOwnerId, Guid SuccessorId) : ICommand;
