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

namespace Common.Domain.Constants;

public static partial class TableMetadata
{
    public const string Account = "accounts";
    public const string AccountFeature = "account_features";
    public const string AccountRegion = "account_regions";
    public const string AccountSettings = "account_settings";
    public const string AccountSupportGrant = "account_support_grants";
    public const string Action = "actions";
    public const string AlertEvent = "alert_events";
    public const string AuditEvent = "audit_events";
    public const string BackgroundJobRun = "background_job_runs";
    public const string Category = "categories";
    public const string Client = "clients";
    public const string Credential = "credentials";
    public const string Device = "devices";
    public const string Document = "documents";
    public const string Login = "logins";
    public const string StaffMember = "staff_members";
    public const string AccountHoliday = "account_holidays";
    public const string StaffCredential = "staff_credentials";
    public const string StaffDeviceRegistration = "staff_device_registrations";
    public const string StaffQualification = "staff_qualifications";
    public const string StaffTransporterAssignment = "staff_transporter_assignments";
    public const string TransporterGroup = "transporter_group";
    public const string StaffGroup = "staff_group";
    public const string TransporterDetectionCursor = "transporter_detection_cursors";
    public const string GeocodingProvider = "geocoding_providers";
    public const string Geofence = "geofences";
    public const string GeofenceEvent = "geofenceevents";
    public const string Group = "groups";
    public const string Operator = "operators";
    public const string OperatorSyncBackoff = "operator_sync_backoffs";
    public const string PointOfInterest = "points_of_interest";
    public const string PlatformAnnouncement = "platform_announcements";
    public const string Policy = "policies";
    public const string Position = "position";
    public const string PublicLinkGrant = "public_link_grants";
    public const string Report = "reports";
    public const string Resource = "resources";
    public const string ResourceAction = "resource_action";
    public const string ResourceActionPolicy = "resource_action_policy";
    public const string ResourceActionRole = "resource_action_role";
    public const string Role = "roles";
    public const string NotificationRule = "notification_rules";
    public const string NotificationDelivery = "notification_deliveries";
    public const string NotificationTemplate = "notification_templates";
    public const string AlertSubscription = "alert_subscriptions";
    public const string ServiceClientPermission = "service_client_permissions";
    public const string Transporter = "transporters";
    public const string TransporterDeviceAssignment = "transporter_device_assignments";
    public const string TransporterPosition = "transporter_position";
    public const string TransporterPositionHistory = "transporter_position_history";
    public const string TransporterType = "transporter_type";
    public const string OperatorHealthCheck = "operator_health_checks";
    public const string OperatorSyncRun = "operator_sync_runs";
    public const string TollStation = "toll_stations";
    public const string TollTariff = "toll_tariffs";
    public const string TollVehicleClass = "toll_vehicle_classes";
    public const string TransporterTollClass = "transporter_toll_classes";
    public const string Trip = "trips";
    public const string TripAssignment = "trip_assignments";
    public const string TripDelivery = "trip_deliveries";
    public const string TripDocument = "trip_documents";
    public const string TripEvent = "trip_events";
    public const string TripPod = "trip_pods";
    public const string TripRoutePlan = "route_plans";
    public const string TripRoutePlanLeg = "route_plan_legs";
    public const string TripShare = "trip_shares";
    public const string TripStop = "trip_stops";
    public const string User = "users";
    public const string UserGroup = "user_group";
    public const string UserSettings = "user_settings";
    public const string UserRole = "user_role";
    public const string UserPolicy = "user_policy";

    // Cross-service integration outbox (security schema): the durable record of a mirror call
    // Security owes Manager.
    public const string OutboxMessage = "outbox_messages";
}
