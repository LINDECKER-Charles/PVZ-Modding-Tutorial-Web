using BoilerplateJWT.API_Layer.Dtos;
using BoilerplateJWT.API_Layer.Dtos.Forum;

namespace BoilerplateJWT.Infrastructure.Services.Application.Forum
{
    public interface ICategoryService
    {
        Task<List<CategoryDto>> List();
        Task<ServiceResult> Create(int actorId, CreateCategoryRequest req);
        Task<ServiceResult> Update(int actorId, int id, UpdateCategoryRequest req);
        Task<ServiceResult> Delete(int actorId, int id);

        Task<List<TagDto>> ListTags();
        Task<ServiceResult> CreateTag(int actorId, CreateTagRequest req);
        Task<ServiceResult> DeleteTag(int actorId, int id);
    }
}
