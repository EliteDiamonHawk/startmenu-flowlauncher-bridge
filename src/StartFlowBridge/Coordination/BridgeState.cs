namespace StartFlowBridge.Coordination;

internal enum BridgeState
{
    Idle,
    WaitingForFlow,
    Flushing,
    Aborting,
    Stopped
}
