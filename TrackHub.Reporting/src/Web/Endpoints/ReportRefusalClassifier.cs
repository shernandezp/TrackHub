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

using Common.Application.Interfaces;

namespace TrackHub.Reporting.Web.Endpoints;

// A refusal the endpoints answer with a 4xx is an outcome; only an unmapped fault or an upstream outage is an Error.
public sealed class ReportRefusalClassifier : IExpectedOutcomeClassifier
{
    public bool IsExpected(Exception exception)
        => ReportEndpointErrors.TryMap(exception, out var result)
            && result is IStatusCodeHttpResult { StatusCode: < StatusCodes.Status500InternalServerError };
}
