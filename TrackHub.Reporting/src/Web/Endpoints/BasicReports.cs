// Copyright (c) 2025 Sergio Hernandez. All rights reserved.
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

using TrackHub.Reporting.Application.Report.Queries.Get;

namespace TrackHub.Reporting.Web.Endpoints;

public class BasicReports : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        app.MapGroup(this)
            .RequireAuthorization()
            .MapPost(GetReport)
            .MapPost(GetReportPreview, "preview");
    }

    // POST /api/BasicReports — streams the rendered report file (xlsx by default, pdf when requested).
    // The `format` field is optional; existing portal payloads without it keep working.
    public async Task<IResult> GetReport(ISender sender, GetReportQuery query, CancellationToken cancellationToken)
    {
        try
        {
            var result = await sender.Send(query, cancellationToken);
            return Results.File(result.Content, result.ContentType, $"{query.ReportCode}{result.FileExtension}");
        }
        catch (Exception ex) when (ReportEndpointErrors.TryMap(ex, out var mapped))
        {
            return mapped;
        }
    }

    // POST /api/BasicReports/preview — returns the JSON preview (first PreviewRows rows + totals).
    public async Task<IResult> GetReportPreview(ISender sender, GetReportPreviewQuery query, CancellationToken cancellationToken)
    {
        try
        {
            var result = await sender.Send(query, cancellationToken);
            return Results.Json(result);
        }
        catch (Exception ex) when (ReportEndpointErrors.TryMap(ex, out var mapped))
        {
            return mapped;
        }
    }
}
