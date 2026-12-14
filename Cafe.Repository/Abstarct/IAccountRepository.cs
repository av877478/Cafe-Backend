using System.Threading.Tasks;
using Cafe.Model.Model;

namespace Cafe.Repository.Abstarct
{
    public interface IAccountRepository
    {
        Task<RegistrationCompletionResponseDto> RegisterAdminAsync(RegistrationRequestDto request, bool isAuthenticatedAdmin = false);
        Task<LoginResponseDto> LoginAsync(LoginRequestDto request);
        Task<UserDto?> GetUserByIdAsync(int id);
    }
}
