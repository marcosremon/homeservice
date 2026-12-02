using HomeService.Application.DataTransferObject.Roomba.PatchRoombaState;
using HomeService.Application.Event;
using HomeService.Application.Interface.Repository;
using HomeService.Infraestructure.BackgroundTasks.Job;
using HomeService.Service.UnitTests.Event;
using HomeService.Transversal.Wrapper.Base;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace HomeService.Service.UnitTests.BackgroundTasks
{
    [Collection(RoombaActivatedEventCollection.Name)]
    public class RoombaActivationHandlerTests
    {
        private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

        private readonly Mock<IRoombaRepository> _roombaRepository = new Mock<IRoombaRepository>();
        private readonly RoombaActivationHandler _handler;

        public RoombaActivationHandlerTests()
        {
            ServiceCollection services = new ServiceCollection();
            services.AddScoped(_ => _roombaRepository.Object);

            _handler = new RoombaActivationHandler(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>());
        }

        #region _okResponse
        private static PatchRoombaStateResponse _okResponse() => new PatchRoombaStateResponse { ResponseCode = ResponseCodes.OK, IsSuccess = true };
        #endregion

        #region Published_IsSavedThroughTheRepository
        [Fact]
        public async Task Published_IsSavedThroughTheRepository()
        {
            PatchRoombaStateRequest request = new PatchRoombaStateRequest { IsActivation = true };
            TaskCompletionSource<PatchRoombaStateRequest> saved = new TaskCompletionSource<PatchRoombaStateRequest>(TaskCreationOptions.RunContinuationsAsynchronously);

            _roombaRepository.Setup(repository => repository.PatchRoombaState(It.IsAny<PatchRoombaStateRequest>()))
                .Callback<PatchRoombaStateRequest>(saved.SetResult)
                .ReturnsAsync(_okResponse());

            await _handler.StartAsync(CancellationToken.None);

            try
            {
                RoombaActivatedEvent.Publish(request);

                Assert.Same(request, await saved.Task.WaitAsync(_timeout));
            }
            finally
            {
                await _handler.StopAsync(CancellationToken.None);
            }
        }
        #endregion

        #region Stopped_NoLongerListens
        [Fact]
        public async Task Stopped_NoLongerListens()
        {
            await _handler.StartAsync(CancellationToken.None);
            await _handler.StopAsync(CancellationToken.None);

            RoombaActivatedEvent.Publish(new PatchRoombaStateRequest());

            _roombaRepository.Verify(repository => repository.PatchRoombaState(It.IsAny<PatchRoombaStateRequest>()), Times.Never);
        }
        #endregion

        #region StopAsync_WaitsForWritesInProgress
        // Al parar el host no se pierde el ultimo estado de la roomba.
        [Fact]
        public async Task StopAsync_WaitsForWritesInProgress()
        {
            TaskCompletionSource<PatchRoombaStateResponse> write = new TaskCompletionSource<PatchRoombaStateResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
            TaskCompletionSource writeStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            _roombaRepository.Setup(repository => repository.PatchRoombaState(It.IsAny<PatchRoombaStateRequest>()))
                .Callback(() => writeStarted.TrySetResult())
                .Returns(write.Task);

            await _handler.StartAsync(CancellationToken.None);
            RoombaActivatedEvent.Publish(new PatchRoombaStateRequest());
            await writeStarted.Task.WaitAsync(_timeout);

            Task stopTask = _handler.StopAsync(CancellationToken.None);
            await Task.Delay(100);
            Assert.False(stopTask.IsCompleted);

            write.SetResult(_okResponse());
            await stopTask.WaitAsync(_timeout);
        }
        #endregion

        #region StopAsync_Cancelled_DoesNotWaitNorThrow
        // Si se agota el tiempo de parada del host, StopAsync sale sin esperar.
        [Fact]
        public async Task StopAsync_Cancelled_DoesNotWaitNorThrow()
        {
            TaskCompletionSource<PatchRoombaStateResponse> write = new TaskCompletionSource<PatchRoombaStateResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
            TaskCompletionSource writeStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            _roombaRepository.Setup(repository => repository.PatchRoombaState(It.IsAny<PatchRoombaStateRequest>()))
                .Callback(() => writeStarted.TrySetResult())
                .Returns(write.Task);

            await _handler.StartAsync(CancellationToken.None);
            RoombaActivatedEvent.Publish(new PatchRoombaStateRequest());
            await writeStarted.Task.WaitAsync(_timeout);

            try
            {
                using CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();
                cancellationTokenSource.Cancel();

                await _handler.StopAsync(cancellationTokenSource.Token).WaitAsync(_timeout);
            }
            finally
            {
                write.SetResult(_okResponse());
            }
        }
        #endregion

        #region RepositoryFailure_KeepsListening
        // Un fallo al guardar no puede dejar al handler sordo para el siguiente evento.
        [Fact]
        public async Task RepositoryFailure_KeepsListening()
        {
            PatchRoombaStateRequest first = new PatchRoombaStateRequest();
            PatchRoombaStateRequest second = new PatchRoombaStateRequest();
            TaskCompletionSource secondSaved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            _roombaRepository.Setup(repository => repository.PatchRoombaState(first)).ThrowsAsync(new InvalidOperationException("sin base de datos"));
            _roombaRepository.Setup(repository => repository.PatchRoombaState(second))
                .Callback(() => secondSaved.TrySetResult())
                .ReturnsAsync(new PatchRoombaStateResponse { ResponseCode = ResponseCodes.NOT_FOUND, IsSuccess = false, Message = "roomba not found" });

            await _handler.StartAsync(CancellationToken.None);

            try
            {
                Assert.Null(Record.Exception(() => RoombaActivatedEvent.Publish(first)));
                Assert.Null(Record.Exception(() => RoombaActivatedEvent.Publish(second)));

                await secondSaved.Task.WaitAsync(_timeout);
            }
            finally
            {
                await _handler.StopAsync(CancellationToken.None);
            }

            _roombaRepository.Verify(repository => repository.PatchRoombaState(first), Times.Once);
            _roombaRepository.Verify(repository => repository.PatchRoombaState(second), Times.Once);
        }
        #endregion
    }
}
