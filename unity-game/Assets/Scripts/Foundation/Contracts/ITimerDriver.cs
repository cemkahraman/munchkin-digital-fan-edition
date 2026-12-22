using System.Threading;
using System.Threading.Tasks;

namespace Munchkin.Foundation.Contracts
{
    public interface ITimerDriver
    {
        Task DelayAsync(int milliseconds, CancellationToken cancellationToken);
    }
}
