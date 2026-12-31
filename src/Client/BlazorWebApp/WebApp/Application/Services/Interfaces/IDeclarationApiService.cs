using CatalogService.Api.Features.Declarations.Dtos;

namespace WebApp.Application.Services.Interfaces
{
    public interface IDeclarationApiService
    {
        Task<List<CompanyMonthlySummaryDto>> GetMonthlySummaryAsync(
            int year,
            int month,
            int? firmaId = null,
            string? declarationType = null,
            bool pasifleriGoster = false);

        Task<int?> CreateAsync(CreateDeclarationRequest request);
        /// <returns>null: kaydedildi; dolu: gösterilecek hata.</returns>
        Task<string?> UpdateAsync(int id, UpdateDeclarationRequest request);
        Task<bool> DeleteAsync(int id);

    }
}
