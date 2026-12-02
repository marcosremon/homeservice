using HomeService.Application.DataTransferObject.Roomba.PatchRoombaState;
using HomeService.Application.Event;

namespace HomeService.Service.UnitTests.Event
{
    // RoombaActivatedEvent es estatico y compartido por todo el proceso: los tests que
    // lo tocan van en la misma coleccion para no correr a la vez, y cada uno se
    // desuscribe al acabar.
    [CollectionDefinition(RoombaActivatedEventCollection.Name)]
    public class RoombaActivatedEventCollection
    {
        public const string Name = "RoombaActivatedEvent";
    }

    [Collection(RoombaActivatedEventCollection.Name)]
    public class RoombaActivatedEventTests
    {
        #region Publish_ReachesEverySubscriber
        [Fact]
        public void Publish_ReachesEverySubscriber()
        {
            PatchRoombaStateRequest request = new PatchRoombaStateRequest();
            List<PatchRoombaStateRequest> first = [];
            List<PatchRoombaStateRequest> second = [];
            Action<PatchRoombaStateRequest> firstHandler = first.Add;
            Action<PatchRoombaStateRequest> secondHandler = second.Add;

            RoombaActivatedEvent.Subscribe(firstHandler);
            RoombaActivatedEvent.Subscribe(secondHandler);

            try
            {
                RoombaActivatedEvent.Publish(request);

                Assert.Same(request, Assert.Single(first));
                Assert.Same(request, Assert.Single(second));
            }
            finally
            {
                RoombaActivatedEvent.Unsubscribe(firstHandler);
                RoombaActivatedEvent.Unsubscribe(secondHandler);
            }
        }
        #endregion

        #region Subscribe_Twice_IsCalledOnce
        [Fact]
        public void Subscribe_Twice_IsCalledOnce()
        {
            List<PatchRoombaStateRequest> received = [];
            Action<PatchRoombaStateRequest> handler = received.Add;

            RoombaActivatedEvent.Subscribe(handler);
            RoombaActivatedEvent.Subscribe(handler);

            try
            {
                RoombaActivatedEvent.Publish(new PatchRoombaStateRequest());

                Assert.Single(received);
            }
            finally
            {
                RoombaActivatedEvent.Unsubscribe(handler);
            }
        }
        #endregion

        #region Unsubscribe_StopsReceiving
        [Fact]
        public void Unsubscribe_StopsReceiving()
        {
            List<PatchRoombaStateRequest> received = [];
            Action<PatchRoombaStateRequest> handler = received.Add;

            RoombaActivatedEvent.Subscribe(handler);
            RoombaActivatedEvent.Unsubscribe(handler);
            RoombaActivatedEvent.Publish(new PatchRoombaStateRequest());

            Assert.Empty(received);
        }
        #endregion

        #region Publish_FailingHandler_DoesNotStopTheOthers
        // RoombaUtils publica desde la conexion MQTT: un suscriptor que lanza no puede
        // tumbarla ni dejar sin el evento a los demas.
        [Fact]
        public void Publish_FailingHandler_DoesNotStopTheOthers()
        {
            List<PatchRoombaStateRequest> received = [];
            Action<PatchRoombaStateRequest> failingHandler = _ => throw new InvalidOperationException("boom");
            Action<PatchRoombaStateRequest> handler = received.Add;

            RoombaActivatedEvent.Subscribe(failingHandler);
            RoombaActivatedEvent.Subscribe(handler);

            try
            {
                Exception? exception = Record.Exception(() => RoombaActivatedEvent.Publish(new PatchRoombaStateRequest()));

                Assert.Null(exception);
                Assert.Single(received);
            }
            finally
            {
                RoombaActivatedEvent.Unsubscribe(failingHandler);
                RoombaActivatedEvent.Unsubscribe(handler);
            }
        }
        #endregion

        #region Publish_HandlerUnsubscribingItself_DoesNotBreakTheLoop
        // Publish recorre una copia: un suscriptor que se quita durante la
        // publicacion no altera la lista que se esta recorriendo.
        [Fact]
        public void Publish_HandlerUnsubscribingItself_DoesNotBreakTheLoop()
        {
            List<PatchRoombaStateRequest> received = [];
            Action<PatchRoombaStateRequest> handler = received.Add;
            Action<PatchRoombaStateRequest>? selfRemoving = null;
            selfRemoving = _ => RoombaActivatedEvent.Unsubscribe(selfRemoving!);

            RoombaActivatedEvent.Subscribe(selfRemoving);
            RoombaActivatedEvent.Subscribe(handler);

            try
            {
                RoombaActivatedEvent.Publish(new PatchRoombaStateRequest());
                RoombaActivatedEvent.Publish(new PatchRoombaStateRequest());

                Assert.Equal(2, received.Count);
            }
            finally
            {
                RoombaActivatedEvent.Unsubscribe(selfRemoving);
                RoombaActivatedEvent.Unsubscribe(handler);
            }
        }
        #endregion
    }
}
