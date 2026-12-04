using System.Diagnostics;

namespace StockFlow.Web.Models
{
    public class ErrorViewModel
    {
        public string? RequestId { get; set; }

        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);

        /// <summary>İsteğin izleme kimliğini taşıyan güvenli hata sayfası modeli.</summary>
        public static ErrorViewModel For(HttpContext httpContext)
        {
            return new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? httpContext.TraceIdentifier
            };
        }
    }
}
