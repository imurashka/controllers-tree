using System;
using System.Collections.Generic;

namespace Playtika.Controllers
{
    public abstract partial class ControllerBase
    {
        /// <summary>
        /// Raised when an exception occurs during disposal of a controller's disposable resources.
        /// Each leaf exception is raised exactly once, even in nested composite disposable hierarchies.
        /// If no handler is subscribed, the exception is silently collected into an
        /// <see cref="AggregateException"/> and propagated up the call stack.
        /// </summary>
        public static event Action<Exception> UnobservedDisposeException;

        internal static void RaiseUnhandledDisposeException(Exception exception)
        {
            UnobservedDisposeException?.Invoke(exception);
        }

        /// <summary>
        /// Executes <paramref name="action"/> inside a try-catch, flattens any caught
        /// <see cref="AggregateException"/> recursively down to leaf exceptions,
        /// raises <see cref="UnobservedDisposeException"/> for each leaf that hasn't
        /// already been raised (i.e. not from a <see cref="ControllerDisposeAggregateException"/>),
        /// and appends all leaf exceptions to <paramref name="exceptionList"/>.
        /// </summary>
        internal static void ExecuteAndCollectExceptions(List<Exception> exceptionList, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                CollectExceptions(exceptionList, e);
            }
        }

        private static void CollectExceptions(List<Exception> exceptionList, Exception exception)
        {
            if (exception is AggregateException aggregate)
            {
                var alreadyRaised = exception is ControllerDisposeAggregateException;

                foreach (var inner in aggregate.InnerExceptions)
                {
                    if (inner is AggregateException)
                    {
                        CollectExceptions(exceptionList, inner);
                    }
                    else
                    {
                        if (!alreadyRaised)
                        {
                            RaiseUnhandledDisposeException(inner);
                        }

                        exceptionList.Add(inner);
                    }
                }
            }
            else
            {
                RaiseUnhandledDisposeException(exception);
                exceptionList.Add(exception);
            }
        }
    }
}