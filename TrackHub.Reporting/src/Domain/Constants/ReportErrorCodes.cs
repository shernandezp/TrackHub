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

namespace TrackHub.Reporting.Domain.Constants;

public static class ReportErrorCodes
{
    public const string AccessDenied = "REPORT_ACCESS_DENIED";
    public const string NotFound = "REPORT_NOT_FOUND";
    public const string UnsupportedFormat = "UNSUPPORTED_REPORT_FORMAT";
    public const string RowLimitExceeded = "REPORT_ROW_LIMIT_EXCEEDED";
    public const string WindowInvalid = "REPORT_WINDOW_INVALID";
    public const string FilterRequired = "REPORT_FILTER_REQUIRED";
}
