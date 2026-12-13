using LogisticsERP.API.Models;
using System.Runtime.CompilerServices;

namespace LogisticsERP.API.Helpers
{
    public class ServiceBaseFunctions
    {
        protected ApiResponse<T> Ok<T>(T data, string message) =>
            new() { Success = true, Message = message, Data = data };

        protected ApiResponse<T> Fail<T>(string message) =>
            new() { Success = false, Message = message, Data = default };

        /// <summary>
        /// Logs the full exception server-side and returns a generic message to
        /// the caller so database / infrastructure details are never exposed.
        /// </summary>
        protected ApiResponse<T> Fail<T>(Exception exception, [CallerMemberName] string member = "")
        {
            ErrorLog.Log(exception, member);
            return new()
            {
                Success = false,
                Message = "An unexpected error occurred while processing the request. Please try again or contact support.",
                Data = default
            };
        }
    }
}
