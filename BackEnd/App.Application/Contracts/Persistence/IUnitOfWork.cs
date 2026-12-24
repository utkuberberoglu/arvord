using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Application.Contracts.Persistence
{
    public interface IUnitOfWork
    {
        Task<int> SaveChangesAsync();

        /// <summary>
        /// A transaction is open on this request's connection (IProcessDataStore.BeginAsync): what it reads may be its own
        /// changes, not yet committed, so it never fills a shared read copy (SharedCopy).
        /// </summary>
        bool InTransaction { get; }

        /// <summary>
        /// Forgets every row this request has read or staged (nothing is saved): work done one after another in one request -
        /// a bulk change - starts each step clean, so a step that failed leaves nothing behind for the next one's save.
        /// </summary>
        void Discard();
    }
}
