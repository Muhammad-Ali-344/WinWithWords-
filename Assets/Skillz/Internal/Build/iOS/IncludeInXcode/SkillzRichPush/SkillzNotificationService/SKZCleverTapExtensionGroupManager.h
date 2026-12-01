//
//  SKZCleverTapExtensionGroupManager.h
//  Skillz
//
//  Created by Skillz Team
//  Copyright © 2025 Skillz. All rights reserved.
//

#import <Foundation/Foundation.h>

NS_ASSUME_NONNULL_BEGIN

@interface SKZCleverTapExtensionGroupManager : NSObject

+ (instancetype)sharedManager;

// Initialize CleverTap with credentials from App Group
- (BOOL)initializeCleverTap;

// Queue a notification lifecycle event into the App Group and attempt a realtime
// send; the queued copy is flushed by the main app when that send does not land.
// `correlationId` is shared with the event's *_raw twin so the two can be joined
// downstream (each keeps its own event_id — the backend's dedupe key).
- (void)queueNotificationEvent:(NSString *)eventName
                      userInfo:(nullable NSDictionary *)userInfo
                 correlationId:(NSString *)correlationId;

// Queue the *_raw twin of a lifecycle event: no parsing, just the whole payload
// stringified under result.raw_notification, plus event_id / correlation_id /
// received_at so it stands on its own.
- (void)queueRawNotificationEvent:(NSString *)eventName
                         userInfo:(nullable NSDictionary *)userInfo
                    correlationId:(NSString *)correlationId;

// Logging method
- (void)logInfo:(NSString *)message;

@end

NS_ASSUME_NONNULL_END
