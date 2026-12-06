using HorizonVR.Actions;

namespace HorizonVR.Scenarios
{
    /// <summary>
    /// Put on a task object to change what dropping it means, e.g. a spoon dropped on the bowl means
    /// "use spoon on bowl" instead of "move spoon into bowl". Return false to keep the default move.
    /// </summary>
    public interface IDropIntent
    {
        bool TryCreateRequest(string objectId, string zoneId, out ActionRequest request);
    }
}
