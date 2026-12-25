// Copyright (c) 2026 Sergio Hernandez. All rights reserved.
//
//  Licensed under the Apache License, Version 2.0 (the "License").
//  You may not use this file except in compliance with the License.
//  You may obtain a copy of the License at
//
//      http://www.apache.org/licenses/LICENSE-2.0
//
//  Unless required by applicable law or agreed to in writing, software
//  distributed under the License is distributed on an "AS IS" BASIS,
//  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//  See the License for the specific language governing permissions and
//  limitations under the License.
//


using TrackHub.TripManagement.Application.Integration.Commands.UpdateTripStatus;

namespace TrackHub.TripManagement.Application.UnitTests;

[TestFixture]
public class UpdateTripStatusCommandHandlerTests
{
    [Test]
    public async Task APartnerCanPauseATripTwice()
    {
        var (handler, writer, _) = Harness(TripStatuses.InProgress);
        var keys = new List<string>();
        writer.Setup(w => w.TransitionTripAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), TripStatuses.Paused, TripEventTypes.TripPaused, TripEventSources.ServiceClient,
                Capture.In(keys), It.IsAny<string?>(), It.IsAny<string?>(), false, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await handler.Handle(Update(TripStatuses.Paused), CancellationToken.None);
        await Task.Delay(1);
        await handler.Handle(Update(TripStatuses.Paused), CancellationToken.None);

        Assert.That(keys, Has.Count.EqualTo(2).And.Unique);
    }

    [Test]
    public async Task APartnerCompletion_SharesThePortalsKeyAndAlert()
    {
        var (handler, writer, alerts) = Harness(TripStatuses.InProgress);
        writer.Setup(w => w.TransitionTripAsync(TestFactory.TripId, TestFactory.AccountId, TripStatuses.Completed, TripEventTypes.TripCompleted,
                TripEventSources.ServiceClient, $"trip-complete:{TestFactory.TripId:N}", It.IsAny<string?>(), It.IsAny<string?>(), false, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var results = await handler.Handle(Update(TripStatuses.Completed), CancellationToken.None);

        Assert.That(results.Single().Succeeded, Is.True);
        alerts.Verify(a => a.EmitAsync(TripEventTypes.TripCompleted, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<TripAlertDto>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    private static UpdateTripStatusCommand Update(string status)
        => new(TestFactory.AccountId, [new TripStatusUpdateItem("EXT-1", status, null)]);

    private static (UpdateTripStatusCommandHandler Handler, Mock<ITripWriter> Writer, Mock<IAlertEmitter> Alerts) Harness(string status)
    {
        var trip = TestFactory.Trip(status);
        var reader = new Mock<ITripReader>();
        reader.Setup(r => r.FindByExternalReferenceAsync(TestFactory.AccountId, "EXT-1", It.IsAny<CancellationToken>())).ReturnsAsync(trip);
        reader.Setup(r => r.GetTripAsync(TestFactory.TripId, TestFactory.AccountId, null, It.IsAny<CancellationToken>())).ReturnsAsync(trip);
        var writer = new Mock<ITripWriter>();
        var alerts = new Mock<IAlertEmitter>();
        return (new UpdateTripStatusCommandHandler(writer.Object, reader.Object, alerts.Object, TestFactory.Logger<UpdateTripStatusCommandHandler>()), writer, alerts);
    }
}
