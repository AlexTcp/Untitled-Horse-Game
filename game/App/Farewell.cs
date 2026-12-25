using System;
using Godot;

namespace HorseGame.App;

/// <summary>
/// Lets the work in the background end before the engine closes. The last to leave the tree, whichever way the game ends.
/// Without it Godot 4.8 now and then stayed in memory for good after the window had gone: a worker thread that finds
/// shaders still waiting to be compiled never reports that it is done, and the engine waits for all reports. More rarely
/// it fell over objects which the garbage collector was still giving back while C# was being shut down.
/// </summary>
public partial class Farewell : Node
{
	public override void _ExitTree()
	{
		// Tasks of low priority start in the order they came. When this one has run, no other is waiting.
		WorkerThreadPool.WaitForTaskCompletion(WorkerThreadPool.AddTask(new Callable(Time.Singleton, Time.MethodName.GetTicksMsec)));
		GC.Collect();
		GC.WaitForPendingFinalizers();
	}
}
