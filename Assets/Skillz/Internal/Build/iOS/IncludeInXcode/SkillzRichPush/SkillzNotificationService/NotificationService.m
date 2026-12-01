#import "NotificationService.h"
#import <CleverTapSDK/CleverTap.h>
#import "SKZCleverTapExtensionGroupManager.h"
#import <os/log.h>

@interface NotificationService ()

@property (nonatomic, strong) void (^contentHandler)(UNNotificationContent *contentToDeliver);
@property (nonatomic, strong) UNMutableNotificationContent *bestAttemptContent;

@end

@implementation NotificationService

- (void)didReceiveNotificationRequest:(UNNotificationRequest *)request withContentHandler:(void (^)(UNNotificationContent * _Nonnull))contentHandler {

    [[SKZCleverTapExtensionGroupManager sharedManager] logInfo:[NSString stringWithFormat:@"🔔 [SKILLZ-NOTIFICATION-SERVICE] Received notification request: %@", request.identifier]];
    [[SKZCleverTapExtensionGroupManager sharedManager] logInfo:[NSString stringWithFormat:@"🔔 [SKILLZ-NOTIFICATION-SERVICE] User info: %@", request.content.userInfo]];

    // Queued before CleverTap init so tracking survives an init failure. The
    // parsed event ships with a raw twin carrying the untouched payload dump;
    // one correlation_id joins the two downstream.
    NSString *correlationId = [[NSUUID UUID] UUIDString];
    [[SKZCleverTapExtensionGroupManager sharedManager] queueNotificationEvent:@"pn_received"
                                                                     userInfo:request.content.userInfo
                                                                correlationId:correlationId];
    [[SKZCleverTapExtensionGroupManager sharedManager] queueRawNotificationEvent:@"pn_received_raw"
                                                                        userInfo:request.content.userInfo
                                                                   correlationId:correlationId];

    // Initialize CleverTap using App Group credentials
    if ([[SKZCleverTapExtensionGroupManager sharedManager] initializeCleverTap]) {
        [[SKZCleverTapExtensionGroupManager sharedManager] logInfo:@"✅ [SKILLZ-NOTIFICATION-SERVICE] CleverTap initialized successfully"];
        // Track notification viewed event if CleverTap initialized successfully
        [[CleverTap sharedInstance] recordNotificationViewedEventWithData:request.content.userInfo];
        [[SKZCleverTapExtensionGroupManager sharedManager] logInfo:@"📊 [SKILLZ-NOTIFICATION-SERVICE] CleverTap notification viewed event recorded"];
    } else {
        [[SKZCleverTapExtensionGroupManager sharedManager] logInfo:@"❌ [SKILLZ-NOTIFICATION-SERVICE] Failed to initialize CleverTap"];
    }

    // Super (CleverTap's media processing) owns content delivery and the
    // expiry path — nothing is held back for the ingestion sends.
    [[SKZCleverTapExtensionGroupManager sharedManager] logInfo:@"🔔 [SKILLZ-NOTIFICATION-SERVICE] Calling super didReceiveNotificationRequest"];
    [super didReceiveNotificationRequest:request withContentHandler:contentHandler];
    [[SKZCleverTapExtensionGroupManager sharedManager] logInfo:@"✅ [SKILLZ-NOTIFICATION-SERVICE] Notification processing completed"];
}


@end