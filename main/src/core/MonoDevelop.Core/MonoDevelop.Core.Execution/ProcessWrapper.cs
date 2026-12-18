// created on 12/18/2004 at 16:28
using System;
using System.Threading;
using System.Diagnostics;
using System.Threading.Tasks;

namespace MonoDevelop.Core.Execution
{
	public delegate void ProcessEventHandler(object sender, string message);

	[System.ComponentModel.DesignerCategory ("Code")]
	public class ProcessWrapper : Process
	{
		bool disposed;
		readonly object lockObj = new object ();
		ProcessAsyncOperation operation;
		IDisposable customCancelToken;
		IDisposable completionRegistration;
		readonly TaskCompletionSource<int> taskCompletionSource = new TaskCompletionSource<int> ();
		readonly TaskCompletionSource started = new TaskCompletionSource (TaskCreationOptions.RunContinuationsAsynchronously);
		Task outputCapture = Task.CompletedTask;
		Task errorCapture = Task.CompletedTask;
		static readonly TimeSpan CaptureDrainTimeout = TimeSpan.FromSeconds (2);
		const int SIGTERM = 15;

		[System.Runtime.InteropServices.DllImport ("libc", SetLastError = true)]
		static extern int kill (int pid, int signal);
		
		public ProcessWrapper ()
		{
			EnableRaisingEvents = true;
			Exited += OnExited;
		}

		public bool CancelRequested { get; private set; }

		public TimeSpan StopGracePeriod { get; set; } = TimeSpan.FromSeconds (5);

		public Task Task => taskCompletionSource.Task;
		public ProcessAsyncOperation ProcessAsyncOperation => operation;

		public new void Start ()
		{
			CheckDisposed ();

			var cs = new CancellationTokenSource ();
			operation = new ProcessAsyncOperation (Task, cs);
			try {
				base.Start ();
				operation.ProcessId = Id;
				completionRegistration = cs.Token.Register (Cancel);

				// We need these wrappers, as the alternatives are not good enough.
				// OutputDataReceived does not persist newlines.
				if (OutputStreamChanged != null)
					outputCapture = Task.Run (CaptureOutput);

				if (ErrorStreamChanged != null)
					errorCapture = Task.Run (CaptureError);
			} finally {
				started.TrySetResult ();
			}
		}

		async Task CaptureOutput ()
		{
			char [] buffer = new char [1024];
			int nr;
			while ((nr = await StandardOutput.ReadAsync (buffer, 0, buffer.Length).ConfigureAwait (false)) > 0) {
				OutputStreamChanged?.Invoke (this, new string (buffer, 0, nr));
			}
		}

		async Task CaptureError ()
		{
			char [] buffer = new char [1024];
			int nr;
			while ((nr = await StandardError.ReadAsync (buffer, 0, buffer.Length).ConfigureAwait (false)) > 0) {
				ErrorStreamChanged?.Invoke (this, new string (buffer, 0, nr));
			}
		}

		public void SetCancellationToken (CancellationToken cancelToken)
		{
			customCancelToken = cancelToken.Register (Cancel);
		}
		
		public void WaitForOutput (int milliseconds)
		{
			CheckDisposed ();
			WaitForExit (milliseconds);
		}
		
		public void WaitForOutput ()
		{
			WaitForOutput (-1);
		}
		
		protected override void Dispose (bool disposing)
		{
			lock (lockObj) {
				KillNow ();
				disposed = true;
			}

			base.Dispose (disposing);
		}
		
		void CheckDisposed ()
		{
			lock (lockObj)
				if (disposed)
					throw new ObjectDisposedException ("ProcessWrapper");
		}
		
		public void Cancel ()
		{
			try {
				lock (lockObj) {
					if (disposed || HasExited)
						return;
					CancelRequested = true;
					if (!AskToStop ()) {
						this.KillProcessTree ();
						return;
					}
				}
				KillAfterGracePeriodAsync ().Ignore ();
			} catch (Exception ex) {
				LoggingService.LogError (ex.ToString ());
			}
		}

		bool AskToStop () => !Platform.IsWindows && StopGracePeriod > TimeSpan.Zero && kill (Id, SIGTERM) == 0;

		async Task KillAfterGracePeriodAsync ()
		{
			if (await Task.WhenAny (Task, Task.Delay (StopGracePeriod)).ConfigureAwait (false) == Task)
				return;
			lock (lockObj) {
				if (!disposed)
					KillNow ();
			}
		}

		void KillNow ()
		{
			try {
				if (!HasExited) {
					CancelRequested = true;
					this.KillProcessTree ();
				}
			} catch (Exception ex) {
				LoggingService.LogError (ex.ToString ());
			}
		}

		static void OnExited (object sender, EventArgs args)
		{
			var pw = (ProcessWrapper)sender;
			pw.OnProcessWrapperExited ();
		}

		void OnProcessWrapperExited ()
		{
			customCancelToken?.Dispose ();
			customCancelToken = null;

			try {
				started.Task.Wait ();
				if (!HasExited)
					WaitForExit ();
				DrainCaptures ();
				taskCompletionSource.TrySetResult (operation.ExitCode = ExitCode);
			} catch {
				taskCompletionSource.TrySetResult (operation?.ExitCode ?? -1);
			}
			completionRegistration?.Dispose ();
			completionRegistration = null;
		}
		
		void DrainCaptures ()
		{
			try {
				Task.WaitAll (new[] { outputCapture, errorCapture }, CaptureDrainTimeout);
			} catch (AggregateException) {
			}
		}

		public event ProcessEventHandler OutputStreamChanged;
		public event ProcessEventHandler ErrorStreamChanged;
	}
}
