using KydlCore.Core;
using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>
    /// D-004: who may move things. In single player / the player's own hosted world the player always may; on a server only an admin may.
    /// Decided on the SERVER for every request (never trust the client); the facts come from ZNet (admin list, who hosts).
    /// </summary>
    internal static class PermissionRules
    {
        internal const string Solo = "single player or own world", Admin = "server admin", NotAdmin = "only server admins may move things";

        /// Expected outcome: Success with the reason that allows it (solo / host, or admin); Rejected for a non-admin on a server.
        internal static OperationResponse<string> Decide(bool requesterHostsTheWorld, bool requesterIsAdmin)
        {
            OperationResponse<string> result =
                requesterHostsTheWorld ? OperationResponse<string>.Success(Solo, Solo)
                : requesterIsAdmin ? OperationResponse<string>.Success(Admin, Admin)
                : OperationResponse<string>.Rejected(NotAdmin);
            if (RuleLog.IsOn()) RuleLog.Verbose($"PermissionRules.Decide(hosts={requesterHostsTheWorld}, admin={requesterIsAdmin}): returns {RuleLog.Shown(result)}");
            return result;
        }
    }
}
