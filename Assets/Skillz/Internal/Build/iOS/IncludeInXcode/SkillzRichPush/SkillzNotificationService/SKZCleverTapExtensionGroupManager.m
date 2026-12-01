//
//  SKZCleverTapExtensionGroupManager.m
//  Skillz
//
//  Created by Skillz Team
//  Copyright © 2025 Skillz. All rights reserved.
//

#import "SKZCleverTapExtensionGroupManager.h"
#import <CleverTapSDK/CleverTap.h>
#import <os/log.h>
#import <sys/utsname.h>

static NSString * const kCleverTapCredentialsKey = @"SKZCleverTapCredentials";
static NSString * const kCleverTapAccountIDKey = @"cleverTapAccountID";
static NSString * const kCleverTapTokenKey = @"cleverTapToken";
static NSString * const kCleverTapRegionKey = @"cleverTapRegion";
static NSString * const kLoggingEnabledKey = @"SKZLoggingEnabled";
static NSString * const kUserIdKey = @"SKZUserId";
static NSString * const kDeviceIdKey = @"SKZDeviceId";
// Written by SKZNotificationEventTracker on every flush.
static NSString * const kUsernameKey = @"SKZUsername";
static NSString * const kGameIdKey = @"SKZGameId";
static NSString * const kSdkVersionKey = @"SKZSdkVersion";
static NSString * const kEnvironmentKey = @"SKZEnvironment";
static NSString * const kPendingNotificationEventsKey = @"SKZPendingNotificationEvents";
static NSString * const kIngestionEndpointURLKey = @"SKZIngestionEndpointURL";
static NSString * const kAppStateKey = @"SKZAppState";
static NSString * const kRecentPushPayloadsKey = @"SKZRecentPushPayloads";
// Published into the main app's Info.plist by postprocess.sh from the
// entitlement that grants the capability. Absent on titles that never
// configured a group, which keep the historical group.<main app bundle id>.
static NSString * const kAppGroupIdentifierInfoKey = @"SkillzAppGroupIdentifier";
// Two records per push (parsed + raw twin), so 100 keeps the same ~50-push
// headroom the single-event queue had.
static const NSUInteger kMaxPendingNotificationEvents = 100;
static const NSUInteger kMaxRecentPushPayloads = 10;
static const NSTimeInterval kRealtimeSendTimeoutSeconds = 10.0;

// Create a dedicated logger for CleverTap Extension Group Manager
static os_log_t clevertapLogger;

@interface SKZCleverTapExtensionGroupManager ()

@property (nonatomic, strong) NSUserDefaults *groupDefaults;
// Set when the App Group container is not reachable from this process, so the
// events say so instead of the failure showing up weeks later as a hole in the
// analytics. See -setupGroupDefaults.
@property (nonatomic, assign) BOOL appGroupUnavailable;

@end

@implementation SKZCleverTapExtensionGroupManager

+ (instancetype)sharedManager {
    static SKZCleverTapExtensionGroupManager *sharedManager = nil;
    static dispatch_once_t onceToken;
    dispatch_once(&onceToken, ^{
        // Initialize the logger with dynamic subsystem
        NSString *bundleID = [[NSBundle mainBundle] bundleIdentifier] ?: @"com.skillz.fallback";
        NSString *subsystem = [NSString stringWithFormat:@"%@.clevertap", bundleID];
        clevertapLogger = os_log_create([subsystem UTF8String], "CleverTapExtensionGroupManager");
        os_log_info(clevertapLogger, "🚀 [SKILLZ-CLEVERTAP-EXTENSION] Initializing SKZCleverTapExtensionGroupManager");
        sharedManager = [[SKZCleverTapExtensionGroupManager alloc] init];
    });
    return sharedManager;
}

- (instancetype)init {
    self = [super init];
    if (self) {
        [self setupGroupDefaults];
    }
    return self;
}

- (void)setupGroupDefaults {
    NSString *appGroupID = [self getAppGroupIdentifier];
    [self logInfo:[NSString stringWithFormat:@"🔧 [SKILLZ-CLEVERTAP-EXTENSION] Setting up App Group defaults with ID: %@", appGroupID]];

    self.groupDefaults = [[NSUserDefaults alloc] initWithSuiteName:appGroupID];

    // initWithSuiteName: hands back a working object even when this process is
    // not entitled to the group — it just writes somewhere the app will never
    // read, so the nil check below never fires and the extension looks healthy.
    // The container URL is the only reliable signal, and it rides onto the
    // events so a broken title shows up on a dashboard, not just in a device log.
    self.appGroupUnavailable = ([[NSFileManager defaultManager]
        containerURLForSecurityApplicationGroupIdentifier:appGroupID] == nil);
    if (self.appGroupUnavailable) {
        [self logInfo:[NSString stringWithFormat:@"❌ [SKILLZ-CLEVERTAP-EXTENSION] App Group container unavailable for ID: %@ — entitlements mismatch, nothing written here reaches the app", appGroupID]];
    }

    if (!self.groupDefaults) {
        [self logInfo:[NSString stringWithFormat:@"❌ [SKILLZ-CLEVERTAP-EXTENSION] Failed to initialize App Group defaults with ID: %@", appGroupID]];
        // Fallback to standard UserDefaults
        self.groupDefaults = [NSUserDefaults standardUserDefaults];
        [self logInfo:@"⚠️ [SKILLZ-CLEVERTAP-EXTENSION] Falling back to standard UserDefaults"];
    } else {
        [self logInfo:[NSString stringWithFormat:@"✅ [SKILLZ-CLEVERTAP-EXTENSION] Successfully initialized with App Group ID: %@", appGroupID]];
    }
}

- (NSString *)getAppGroupIdentifier {
    [self logInfo:@"🔍 [SKILLZ-CLEVERTAP-EXTENSION] Getting App Group identifier"];

    // This manager only exists in extensions, so we need to get the main app's bundle
    // Navigate up two directory levels: MY_APP.app/PlugIns/MY_APP_EXTENSION.appex
    NSBundle *extensionBundle = [NSBundle mainBundle];
    NSURL *mainAppURL = [[extensionBundle.bundleURL URLByDeletingLastPathComponent] URLByDeletingLastPathComponent];
    NSBundle *mainAppBundle = [NSBundle bundleWithURL:mainAppURL];

    if (!mainAppBundle) {
        // Unreachable in a well-formed bundle: the traversal above only fails if
        // the appex is not inside MY_APP.app/PlugIns. The constant is inherited —
        // it was a nil guard so stringWithFormat could not yield "group.(null)",
        // never a usable group, since no app is entitled to it.
        //
        // Deliberately not aligned with the app's com.default.fallback: the two
        // sides cannot agree here whatever value is used, because the app resolves
        // from its own bundle, always finds it, and so never reaches a fallback.
        // Changing the string would look like it restored the invariant without
        // doing so.
        [self logInfo:@"⚠️ [SKILLZ-CLEVERTAP-EXTENSION] Could not find main app bundle. Using fallback."];
        return @"group.com.skillz.fallback";
    }

    // The main app's Info.plist is the single input both processes read, so the
    // app and this extension cannot resolve to different groups — and it is
    // readable on a cold device where the app has never launched. Mirrors
    // +[SKZCleverTapGroupManager resolvedAppGroupIdentifierForAppBundle:].
    id configured = [mainAppBundle objectForInfoDictionaryKey:kAppGroupIdentifierInfoKey];
    NSString *appGroupID;
    if ([configured isKindOfClass:[NSString class]] && [configured length] > 0) {
        appGroupID = configured;
        [self logInfo:[NSString stringWithFormat:@"✅ [SKILLZ-CLEVERTAP-EXTENSION] App Group ID from main app Info.plist: %@", appGroupID]];
    } else {
        NSString *bundleID = mainAppBundle.bundleIdentifier ?: @"com.default.fallback";
        appGroupID = [NSString stringWithFormat:@"group.%@", bundleID];
        [self logInfo:[NSString stringWithFormat:@"🔧 [SKILLZ-CLEVERTAP-EXTENSION] No %@ in main app Info.plist, derived App Group ID: %@", kAppGroupIdentifierInfoKey, appGroupID]];
    }
    return appGroupID;
}

- (BOOL)isLoggingEnabled {
    // Default to YES if not set
    BOOL enabled = [self.groupDefaults objectForKey:kLoggingEnabledKey] ? 
                   [self.groupDefaults boolForKey:kLoggingEnabledKey] : YES;
    return enabled;
}

- (void)logInfo:(NSString *)message {
    if ([self isLoggingEnabled]) {
        os_log_info(clevertapLogger, "%{public}@", message);
    }
}

- (NSString *)getUserId {
    NSString *userId = [self.groupDefaults objectForKey:kUserIdKey];
    if (userId) {
        [self logInfo:[NSString stringWithFormat:@"👤 [SKILLZ-CLEVERTAP-EXTENSION] Retrieved userId from App Group: %@", userId]];
    } else {
        [self logInfo:@"👤 [SKILLZ-CLEVERTAP-EXTENSION] No userId found in App Group"];
    }
    return userId ?: @"";
}

// The Skillz install id the main app persisted to the App Group (the extension
// cannot link Skillz.framework, so it cannot read SKZSECURITY itself). Empty
// until the app has run and saved it — same lifecycle as userId.
- (NSString *)getDeviceId {
    NSString *deviceId = [self.groupDefaults objectForKey:kDeviceIdKey];
    return [deviceId isKindOfClass:[NSString class]] ? deviceId : @"";
}

- (NSString *)groupStringForKey:(NSString *)key {
    NSString *value = [self.groupDefaults objectForKey:key];
    return [value isKindOfClass:[NSString class]] ? value : @"";
}

- (void)setCleverTapUserId {
    NSString *userId = [self getUserId];
    if (userId && userId.length > 0) {
        // Set user identity in CleverTap similar to how it's done in SKZCleverTapHelper
        NSDictionary *userParams = @{@"Identity": userId};
        [[CleverTap sharedInstance] onUserLogin:userParams];
        [self logInfo:[NSString stringWithFormat:@"👤 [SKILLZ-CLEVERTAP-EXTENSION] Set CleverTap user identity: %@", userId]];
    } else {
        [self logInfo:@"👤 [SKILLZ-CLEVERTAP-EXTENSION] No userId available to set in CleverTap"];
    }
}

- (void)queueNotificationEvent:(NSString *)eventName
                      userInfo:(NSDictionary *)userInfo
                 correlationId:(NSString *)correlationId {
    NSMutableDictionary *attributes = [NSMutableDictionary dictionary];
    if (correlationId.length > 0) {
        attributes[@"correlation_id"] = correlationId;
    }
    // APNs campaign payloads carry the compact key W$id; wzrk_id is the legacy
    // long form. Internal pushes have neither.
    id ctCampaignId = userInfo[@"wzrk_id"] ?: userInfo[@"W$id"];
    if ([ctCampaignId isKindOfClass:[NSString class]]) {
        attributes[@"ct_campaign_id"] = ctCampaignId;
    }
    // CleverTap uses wzrk_dl, internal pushes deepLinkUrl. Feeds the cache
    // below, which the foreground toast-click gate looks up by URL.
    id deepLink = userInfo[@"wzrk_dl"] ?: userInfo[@"deepLinkUrl"];
    if ([deepLink isKindOfClass:[NSString class]]) {
        attributes[@"deeplink_url"] = deepLink;
    }
    attributes[@"is_clevertap_notif"] = (userInfo[@"wzrk_pid"] || userInfo[@"wzrk_id"] || userInfo[@"W$id"] || userInfo[@"wzrk_ck"] || userInfo[@"wzrk_dl"]) ? @"true" : @"false";

    // Internal-portal campaign id: the notification template id, sent as a
    // top-level payload key (string or number).
    id templateId = userInfo[@"notificationTemplateId"]
        ?: (userInfo[@"notification-template-id"] ?: userInfo[@"notification_template_id"]);
    if ([templateId isKindOfClass:[NSNumber class]]) {
        attributes[@"internal_campaign_id"] = [templateId stringValue];
    } else if ([templateId isKindOfClass:[NSString class]] && [templateId length] > 0) {
        attributes[@"internal_campaign_id"] = templateId;
    }

    // A missing value means the app never ran — "closed". Approximate for
    // force-killed apps, where the last recorded value can be stale.
    NSString *appState = [self.groupDefaults stringForKey:kAppStateKey];
    attributes[@"app_state"] = (appState.length > 0) ? appState : @"closed";

    NSString *nowMs = [NSString stringWithFormat:@"%.0f", [[NSDate date] timeIntervalSince1970] * 1000];
    attributes[@"received_at"] = nowMs;
    // Minted here, not at send time: the realtime send and a later flush must
    // share one event_id so the backend can dedupe.
    attributes[@"event_id"] = [[NSUUID UUID] UUIDString];
    // Only the realtime send can carry this out: when the group is unreachable
    // the queued copy lands somewhere the app will never flush.
    if (self.appGroupUnavailable) {
        attributes[@"app_group_unavailable"] = @"true";
    }

    // Snowflake maps `result` (a_result) as the event's detail object — same
    // convention as the Android tracker, so realtime and flushed events match.
    NSData *resultData = [NSJSONSerialization isValidJSONObject:attributes]
        ? [NSJSONSerialization dataWithJSONObject:attributes options:0 error:nil]
        : nil;
    NSString *resultString = resultData
        ? [[NSString alloc] initWithData:resultData encoding:NSUTF8StringEncoding] : nil;
    if (resultString) {
        attributes[@"result"] = resultString;
    }

    // Keyed by deep link so the main app's click handler, which only sees the
    // URL, can recover the campaign ids and the raw payload. Written once per push.
    if ([eventName isEqualToString:@"pn_received"]) {
        [self cacheRecentPushPayloadWithAttributes:attributes
                                        rawPayload:[self stringifyPayload:userInfo]];
    }

    [self enqueueEventRecordWithName:eventName attributes:attributes receivedAt:nowMs];
}

// Attributes for the *_raw twin: nothing but the whole payload, stringified
// verbatim under result.raw_notification (a_result in Snowflake).
- (void)queueRawNotificationEvent:(NSString *)eventName
                         userInfo:(NSDictionary *)userInfo
                    correlationId:(NSString *)correlationId {
    NSMutableDictionary *attributes = [NSMutableDictionary dictionary];
    NSString *nowMs = [NSString stringWithFormat:@"%.0f", [[NSDate date] timeIntervalSince1970] * 1000];
    // Minted here, not at send time: the realtime send and a later flush must
    // share one event_id so the backend can dedupe.
    attributes[@"event_id"] = [[NSUUID UUID] UUIDString];
    if (correlationId.length > 0) {
        attributes[@"correlation_id"] = correlationId;
    }
    if (self.appGroupUnavailable) {
        attributes[@"app_group_unavailable"] = @"true";
    }
    // The delivery time, so a dump replayed from the queue is self-describing.
    attributes[@"received_at"] = nowMs;
    NSDictionary *result = @{@"raw_notification": [self stringifyPayload:userInfo]};
    NSData *resultData = [NSJSONSerialization dataWithJSONObject:result options:0 error:nil];
    NSString *resultString = resultData
        ? [[NSString alloc] initWithData:resultData encoding:NSUTF8StringEncoding] : nil;
    if (resultString) {
        attributes[@"result"] = resultString;
    }
    [self enqueueEventRecordWithName:eventName attributes:attributes receivedAt:nowMs];
}

// The whole APNs payload as one JSON string, keys untouched. A payload that is
// not JSON-serializable (never seen from APNs) becomes a JSON marker naming its
// keys — never the plist-style description, which neither JS nor the warehouse
// can parse, so the gap is countable instead of a silent all-null parse.
- (NSString *)stringifyPayload:(NSDictionary *)userInfo {
    if (![userInfo isKindOfClass:[NSDictionary class]]) {
        return @"";
    }
    if ([NSJSONSerialization isValidJSONObject:userInfo]) {
        NSData *data = [NSJSONSerialization dataWithJSONObject:userInfo options:0 error:nil];
        NSString *string = data ? [[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding] : nil;
        if (string.length > 0) {
            return string;
        }
    }
    NSMutableArray *keys = [NSMutableArray array];
    for (id key in userInfo.allKeys) {
        if ([key isKindOfClass:[NSString class]]) {
            [keys addObject:key];
        }
    }
    NSDictionary *marker = @{@"skz_unserializable_payload": @YES, @"keys": keys};
    NSData *markerData = [NSJSONSerialization dataWithJSONObject:marker options:0 error:nil];
    NSString *markerString = markerData
        ? [[NSString alloc] initWithData:markerData encoding:NSUTF8StringEncoding] : nil;
    return markerString ?: @"{\"skz_unserializable_payload\":true}";
}

- (void)enqueueEventRecordWithName:(NSString *)eventName
                        attributes:(NSDictionary *)attributes
                        receivedAt:(NSString *)nowMs {
    NSString *queueId = [[NSUUID UUID] UUIDString];
    NSDictionary *record = @{
        @"queue_id": queueId,
        @"event_name": eventName,
        @"received_at": nowMs,
        @"attributes": attributes
    };

    // Queue first: the extension dies as soon as the content handler completes,
    // so a cut-off request must not lose the event. Worst case is a duplicate.
    BOOL queued = NO;
    NSArray *existing = [self.groupDefaults arrayForKey:kPendingNotificationEventsKey] ?: @[];
    if (existing.count >= kMaxPendingNotificationEvents) {
        [self logInfo:[NSString stringWithFormat:@"⚠️ [SKILLZ-CLEVERTAP-EXTENSION] Pending notification event queue full, dropping: %@", eventName]];
    } else {
        NSMutableArray *pending = [existing mutableCopy];
        [pending addObject:record];
        [self.groupDefaults setObject:pending forKey:kPendingNotificationEventsKey];
        [self.groupDefaults synchronize];
        queued = YES;
        [self logInfo:[NSString stringWithFormat:@"📊 [SKILLZ-CLEVERTAP-EXTENSION] Queued %@ (%lu pending) attributes: %@", eventName, (unsigned long)pending.count, attributes]];
    }

    [self attemptRealtimeSendForRecord:record dequeueOnSuccess:queued];
}

// Appends to the App Group recent-payloads cache (newest last), pruning to the
// cap. Plist-safe values only.
- (void)cacheRecentPushPayloadWithAttributes:(NSDictionary *)attributes
                                  rawPayload:(NSString *)rawPayload {
    NSString *deepLink = attributes[@"deeplink_url"];
    if (![deepLink isKindOfClass:[NSString class]] || deepLink.length == 0) {
        return; // nothing to key the click lookup on
    }
    NSMutableDictionary *entry = [NSMutableDictionary dictionary];
    entry[@"deeplink_url"] = deepLink;
    entry[@"ts"] = @([[NSDate date] timeIntervalSince1970]);
    for (NSString *key in @[@"ct_campaign_id", @"internal_campaign_id"]) {
        if ([attributes[key] isKindOfClass:[NSString class]]) {
            entry[key] = attributes[key];
        }
    }
    // Rides along so the main app's URL-only click hooks can emit the
    // pn_clicked_raw twin for this delivery.
    if ([rawPayload isKindOfClass:[NSString class]] && rawPayload.length > 0) {
        entry[@"raw_notification"] = rawPayload;
    }
    NSArray *existing = [self.groupDefaults arrayForKey:kRecentPushPayloadsKey] ?: @[];
    NSMutableArray *recent = [existing mutableCopy];
    [recent addObject:entry];
    while (recent.count > kMaxRecentPushPayloads) {
        [recent removeObjectAtIndex:0];
    }
    [self.groupDefaults setObject:recent forKey:kRecentPushPayloadsKey];
    [self.groupDefaults synchronize];
}

#pragma mark - Realtime ingestion send

- (void)attemptRealtimeSendForRecord:(NSDictionary *)record dequeueOnSuccess:(BOOL)dequeueOnSuccess {
    NSString *endpoint = [self.groupDefaults stringForKey:kIngestionEndpointURLKey];
    if (endpoint.length == 0) {
        [self logInfo:@"📡 [SKILLZ-CLEVERTAP-EXTENSION] No ingestion endpoint in App Group yet, skipping realtime send"];
        return;
    }
    NSURL *url = [NSURL URLWithString:endpoint];
    if (!url) {
        [self logInfo:[NSString stringWithFormat:@"❌ [SKILLZ-CLEVERTAP-EXTENSION] Invalid ingestion endpoint: %@", endpoint]];
        return;
    }

    NSDictionary *payload = [self buildSingleEventBatchForRecord:record];
    if (![NSJSONSerialization isValidJSONObject:payload]) {
        [self logInfo:@"❌ [SKILLZ-CLEVERTAP-EXTENSION] Realtime payload is not valid JSON, skipping send"];
        return;
    }
    NSError *jsonError = nil;
    NSData *body = [NSJSONSerialization dataWithJSONObject:payload options:0 error:&jsonError];
    if (!body) {
        [self logInfo:[NSString stringWithFormat:@"❌ [SKILLZ-CLEVERTAP-EXTENSION] Could not serialize realtime payload: %@", jsonError.localizedDescription]];
        return;
    }

    NSMutableURLRequest *request = [NSMutableURLRequest requestWithURL:url];
    request.HTTPMethod = @"POST";
    request.HTTPBody = body;
    request.timeoutInterval = kRealtimeSendTimeoutSeconds;
    [request setValue:@"application/json; charset=utf-8" forHTTPHeaderField:@"Content-Type"];

    NSString *eventName = record[@"event_name"];
    NSString *queueId = record[@"queue_id"];
    [self logInfo:[NSString stringWithFormat:@"📡 [SKILLZ-CLEVERTAP-EXTENSION] Sending realtime %@ to %@", eventName, endpoint]];

    // Fire-and-forget: content delivery may suspend the extension and cut
    // this off mid-flight — the queued copy (same event_id) covers it.
    NSURLSessionDataTask *task = [[NSURLSession sharedSession] dataTaskWithRequest:request
        completionHandler:^(NSData *data, NSURLResponse *response, NSError *error) {
            NSInteger statusCode = [response isKindOfClass:[NSHTTPURLResponse class]]
                ? ((NSHTTPURLResponse *)response).statusCode : 0;
            BOOL success = (error == nil && statusCode >= 200 && statusCode < 300);
            NSString *responseBody = data.length > 0
                ? [[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding] : @"";
            if (success) {
                [self logInfo:[NSString stringWithFormat:@"✅ [SKILLZ-CLEVERTAP-EXTENSION] Realtime %@ sent (%ld) response: %@", eventName, (long)statusCode, responseBody]];
                if (dequeueOnSuccess && queueId.length > 0) {
                    [self removeQueuedEventWithId:queueId];
                }
            } else {
                [self logInfo:[NSString stringWithFormat:@"⚠️ [SKILLZ-CLEVERTAP-EXTENSION] Realtime %@ failed (%ld, %@) response: %@ — queued copy will be flushed by the main app", eventName, (long)statusCode, error.localizedDescription, responseBody]];
            }
        }];
    [task resume];
}

// Mirrors SKZEventPayloadBuilder's single-event schema inside the standard
// {batch_id, events} envelope, using only extension-safe sources.
- (NSDictionary *)buildSingleEventBatchForRecord:(NSDictionary *)record {
    long long nowMs = (long long)([[NSDate date] timeIntervalSince1970] * 1000);
    long long receivedAtMs = nowMs;
    NSString *receivedAt = record[@"received_at"];
    if ([receivedAt isKindOfClass:[NSString class]] && receivedAt.length > 0) {
        receivedAtMs = [receivedAt longLongValue];
    }

    NSBundle *mainAppBundle = [self mainAppBundle];
    NSString *bundleId = mainAppBundle.bundleIdentifier ?: @"";
    NSString *versionName = [mainAppBundle.infoDictionary objectForKey:@"CFBundleShortVersionString"] ?: @"";
    NSString *versionCode = [mainAppBundle.infoDictionary objectForKey:@"CFBundleVersion"] ?: @"";
    NSString *appTitle = [mainAppBundle.infoDictionary objectForKey:@"CFBundleDisplayName"]
        ?: ([mainAppBundle.infoDictionary objectForKey:@"CFBundleName"] ?: @"");
    // Same shape as UIDevice.systemVersion in SKZEventPayloadBuilder ("17.4",
    // "17.4.1") — operatingSystemVersionString is "Version 17.4 (Build …)".
    NSOperatingSystemVersion osv = [[NSProcessInfo processInfo] operatingSystemVersion];
    NSString *osVersion = osv.patchVersion > 0
        ? [NSString stringWithFormat:@"%ld.%ld.%ld", (long)osv.majorVersion, (long)osv.minorVersion, (long)osv.patchVersion]
        : [NSString stringWithFormat:@"%ld.%ld", (long)osv.majorVersion, (long)osv.minorVersion];
    NSString *userId = [self getUserId];

    NSMutableDictionary *attributes = [NSMutableDictionary dictionary];
    NSDictionary *storedAttributes = record[@"attributes"];
    if ([storedAttributes isKindOfClass:[NSDictionary class]]) {
        [attributes addEntriesFromDictionary:storedAttributes];
    }
    // Always present; a delivery has no session, so anything the payload lacks is
    // explicit null. Added only here — NSNull is not plist-safe.
    if (!attributes[@"ct_campaign_id"]) {
        attributes[@"ct_campaign_id"] = [NSNull null];
    }
    if (!attributes[@"internal_campaign_id"]) {
        attributes[@"internal_campaign_id"] = [NSNull null];
    }
    if (!attributes[@"deeplink_url"]) {
        attributes[@"deeplink_url"] = [NSNull null];
    }
    if (!attributes[@"entry_method"]) {
        attributes[@"entry_method"] = [NSNull null];
    }
    attributes[@"bundleId"] = bundleId;
    attributes[@"gameVersion"] = [NSString stringWithFormat:@"%@ (%@)", versionName, versionCode];
    attributes[@"time"] = @(receivedAtMs);
    attributes[@"platform"] = @"iOS";
    attributes[@"OS"] = osVersion;
    attributes[@"userId"] = userId;
    attributes[@"deviceId"] = [self getDeviceId];
    // Same attribute keys as SKZEventPayloadBuilder.
    attributes[@"username"] = [self groupStringForKey:kUsernameKey];
    attributes[@"gameId"] = [self groupStringForKey:kGameIdKey];
    attributes[@"sdkVersion"] = [self groupStringForKey:kSdkVersionKey];
    attributes[@"environment"] = [self groupStringForKey:kEnvironmentKey];
    if (!attributes[@"event_id"]) {
        attributes[@"event_id"] = [[NSUUID UUID] UUIDString];
    }
    if (!attributes[@"schema_version"]) {
        attributes[@"schema_version"] = @"1";
    }
    if (!attributes[@"lifecycle_phase"]) {
        attributes[@"lifecycle_phase"] = @"background";
    }
    NSString *sessionId = [[NSUUID UUID] UUIDString];
    if (!attributes[@"session_id"]) {
        attributes[@"session_id"] = sessionId;
    }

    NSDictionary *eventPayload = @{
        @"event_type": record[@"event_name"] ?: @"",
        @"event_timestamp": @(receivedAtMs),
        @"arrival_timestamp": @(nowMs),
        @"event_version": @"1",
        @"application": @{
            @"app_id": bundleId,
            @"package_name": bundleId,
            @"version_name": versionName,
            @"version_code": versionCode,
            @"title": appTitle,
            @"sdk": @{ @"name": @"skillz-sdk" }
        },
        @"client": @{ @"client_id": @"ios" },
        @"device": @{
            @"make": @"Apple",
            @"model": [self deviceModel],
            @"platform": @{ @"name": @"iOS", @"version": osVersion },
            @"locale": @{
                @"code": [[NSLocale currentLocale] localeIdentifier] ?: @"",
                @"language": [[[NSLocale currentLocale] objectForKey:NSLocaleLanguageCode] uppercaseString] ?: @"",
                @"country": [[[NSLocale currentLocale] objectForKey:NSLocaleCountryCode] uppercaseString] ?: @""
            }
        },
        @"session": @{ @"session_id": sessionId, @"start_timestamp": @(nowMs) },
        @"attributes": attributes,
        @"metrics": @{}
    };

    return @{
        @"batch_id": [[NSUUID UUID] UUIDString],
        @"events": @{ [[NSUUID UUID] UUIDString]: eventPayload }
    };
}

- (NSString *)deviceModel {
    struct utsname systemInfo;
    uname(&systemInfo);
    NSString *model = [NSString stringWithCString:systemInfo.machine encoding:NSUTF8StringEncoding];
    return model ?: @"";
}

- (NSBundle *)mainAppBundle {
    // Same traversal as getAppGroupIdentifier: MY_APP.app/PlugIns/MY_APP_EXTENSION.appex
    NSBundle *extensionBundle = [NSBundle mainBundle];
    NSURL *mainAppURL = [[extensionBundle.bundleURL URLByDeletingLastPathComponent] URLByDeletingLastPathComponent];
    return [NSBundle bundleWithURL:mainAppURL] ?: extensionBundle;
}

- (void)removeQueuedEventWithId:(NSString *)queueId {
    @synchronized (self) {
        NSArray *pending = [self.groupDefaults arrayForKey:kPendingNotificationEventsKey];
        if (pending.count == 0) {
            return;
        }
        NSMutableArray *remaining = [NSMutableArray array];
        for (NSDictionary *record in pending) {
            if (![record isKindOfClass:[NSDictionary class]] ||
                ![queueId isEqualToString:record[@"queue_id"]]) {
                [remaining addObject:record];
            }
        }
        [self.groupDefaults setObject:remaining forKey:kPendingNotificationEventsKey];
        [self.groupDefaults synchronize];
        [self logInfo:@"🧹 [SKILLZ-CLEVERTAP-EXTENSION] Removed queued event after realtime send"];
    }
}

- (BOOL)initializeCleverTap {
    [self logInfo:@"🚀 [SKILLZ-CLEVERTAP-EXTENSION] Starting CleverTap initialization"];

    NSDictionary *credentials = [self.groupDefaults objectForKey:kCleverTapCredentialsKey];

    if (!credentials) {
        [self logInfo:@"❌ [SKILLZ-CLEVERTAP-EXTENSION] No credentials found in App Group"];
        return NO;
    }

    [self logInfo:@"✅ [SKILLZ-CLEVERTAP-EXTENSION] Found credentials in App Group"];

    NSString *accountID = credentials[kCleverTapAccountIDKey];
    NSString *token = credentials[kCleverTapTokenKey];
    NSString *region = credentials[kCleverTapRegionKey] ?: @"us1";

    if (!accountID || !token) {
        [self logInfo:[NSString stringWithFormat:@"❌ [SKILLZ-CLEVERTAP-EXTENSION] Missing required credentials (accountID: %@, token: %@)",
                       accountID ? @"present" : @"missing",
                       token ? @"present" : @"missing"]];
        return NO;
    }

    // Mask sensitive credentials for logging
    NSString *maskedAccountID = accountID.length > 4 ? 
        [NSString stringWithFormat:@"%@****", [accountID substringToIndex:4]] : @"****";
    NSString *maskedToken = token.length > 4 ? 
        [NSString stringWithFormat:@"%@****", [token substringToIndex:4]] : @"****";
    
    [self logInfo:[NSString stringWithFormat:@"🔧 [SKILLZ-CLEVERTAP-EXTENSION] Configuring CleverTap with account ID: %@, region: %{public}@", maskedAccountID, region]];

    // Configure CleverTap for app extension
    [CleverTap setCredentialsWithAccountID:accountID
                                     token:token
                                    region:region];

    // Set debug level based on logging flag
    if ([self isLoggingEnabled]) {
        [CleverTap setDebugLevel:3];
        [self logInfo:@"🐛 [SKILLZ-CLEVERTAP-EXTENSION] Debug mode enabled"];
    } else {
        [CleverTap setDebugLevel:0];
    }

    // Set user identity in CleverTap if available
    [self setCleverTapUserId];

    [self logInfo:[NSString stringWithFormat:@"✅ [SKILLZ-CLEVERTAP-EXTENSION] CleverTap initialized successfully for extension with account ID: %@", accountID]];
    return YES;
}

@end
