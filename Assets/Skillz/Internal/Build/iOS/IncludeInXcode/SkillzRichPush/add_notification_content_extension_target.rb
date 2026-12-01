require 'xcodeproj'
require 'fileutils'
$stdout.sync = true

begin
  project_path = ENV['PROJECT_FILE_PATH']
  build_directory = ENV['BUILT_PRODUCTS_DIR']
  main_app_target_name = ENV['TARGET_NAME']
  project_folder_path = ENV['PROJECT_FOLDER_PATH']
  project_bundle_id = ENV['BUNDLE_ID']
  PROVISIONING_PROFILE_SPECIFIER = ENV['PROVISIONING_PROFILE_SPECIFIER']

  puts "project_path:#{project_path}, project_folder_path:#{project_folder_path}"
  if project_path.to_s.empty? || build_directory.to_s.empty? || main_app_target_name.to_s.empty?
    puts "❌ Missing required environment variables."
    exit 1
  end

  project = Xcodeproj::Project.open(project_path)
  target_name = 'SkillzNotificationContentExtension'
  platform = :ios
  deployment_target = '10.0'
  plist_path = File.join(project_folder_path, 'SkillzNotificationContentExtension/Info.plist')


  if project.targets.any? { |t| t.name == target_name }
    puts "⚠️ Target '#{target_name}' already exists."
    exit 1
  end

  widget_target = project.new_target(:app_extension, target_name, platform, deployment_target)

  # Create proper product reference
  appex_ref = project.products_group.children.find do |child|
    child.path == "#{target_name}.appex"
  end

  unless appex_ref
    appex_ref = project.products_group.new_file("#{target_name}.appex")
    appex_ref.name = "#{target_name}.appex"
    appex_ref.path = "#{target_name}.appex"
    appex_ref.explicit_file_type = 'wrapper.app-extension'
    appex_ref.source_tree = 'BUILT_PRODUCTS_DIR'
  end
  widget_target.product_reference = appex_ref

  group = project.main_group[target_name] || project.main_group.new_group(target_name)

  main_app_target = project.targets.find { |t| t.name == main_app_target_name }

  widget_target.build_configurations.each do |config|
    main_config = main_app_target.build_configurations.find { |c| c.name == config.name }

    if main_config
      config.build_settings['DEVELOPMENT_TEAM'] = main_config.build_settings['DEVELOPMENT_TEAM']
      config.build_settings['CODE_SIGN_STYLE'] = main_config.build_settings['CODE_SIGN_STYLE'] || 'Manual'
      config.build_settings['CODE_SIGN_IDENTITY'] = main_config.build_settings['CODE_SIGN_IDENTITY']
      config.build_settings['CODE_SIGN_IDENTITY[sdk=iphoneos*]'] = main_config.build_settings['CODE_SIGN_IDENTITY[sdk=iphoneos*]']
      config.build_settings['PROVISIONING_PROFILE_SPECIFIER'] = "#{PROVISIONING_PROFILE_SPECIFIER} Content Extension"
    end

    config.build_settings['PRODUCT_BUNDLE_IDENTIFIER'] = "#{project_bundle_id}.#{target_name}"
    config.build_settings['TARGETED_DEVICE_FAMILY'] = '1,2'
    config.build_settings['INFOPLIST_FILE'] = plist_path
    config.build_settings['CURRENT_PROJECT_VERSION'] = '1'
    config.build_settings['GENERATE_INFOPLIST_FILE'] = 'YES'
    config.build_settings['INFOPLIST_KEY_CFBundleDisplayName'] = 'SkillzNotificationContentExtension'
    config.build_settings['INFOPLIST_KEY_NSHumanReadableCopyright'] = ''
    config.build_settings['LD_RUNPATH_SEARCH_PATHS'] = [
      '$(inherited)',
      '@executable_path/Frameworks',
      '@executable_path/../../Frameworks'
    ]
    config.build_settings['MARKETING_VERSION'] = '1.0'
    config.build_settings['PRODUCT_NAME'] = '$(TARGET_NAME)'
    config.build_settings['SKIP_INSTALL'] = 'YES'
    config.build_settings['SWIFT_EMIT_LOC_STRINGS'] = 'YES'
  end

  plist_content = <<~XML
    <?xml version="1.0" encoding="UTF-8"?>
    <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
    <plist version="1.0">
    <dict>
    	<key>Application App Transport Security Settings</key>
    	<dict>
    		<key>Allow Arbitrary Loads</key>
    		<true/>
    	</dict>
    	<key>CFBundleDevelopmentRegion</key>
    	<string>en</string>
    	<key>CFBundleDisplayName</key>
    	<string>NotificationContent</string>
    	<key>CFBundleExecutable</key>
    	<string>$(EXECUTABLE_NAME)</string>
    	<key>CFBundleIdentifier</key>
    	<string>$(PRODUCT_BUNDLE_IDENTIFIER)</string>
    	<key>CFBundleInfoDictionaryVersion</key>
    	<string>6.0</string>
    	<key>CFBundleName</key>
    	<string>$(PRODUCT_NAME)</string>
    	<key>CFBundlePackageType</key>
    	<string>XPC!</string>
    	<key>CFBundleShortVersionString</key>
    	<string>1.0</string>
    	<key>CFBundleVersion</key>
    	<string>1</string>
    	<key>NSExtension</key>
    	<dict>
    		<key>NSExtensionAttributes</key>
    		<dict>
    			<key>UNNotificationExtensionCategory</key>
    			<string>CTNotification</string>
    			<key>UNNotificationExtensionUserInteractionEnabled</key>
    			<string>1</string>
    			<key>UNNotificationExtensionDefaultContentHidden</key>
    			<true/>
    			<key>UNNotificationExtensionInitialContentSizeRatio</key>
    			<real>0.1</real>
    		</dict>
    		<key>NSExtensionMainStoryboard</key>
    		<string>MainInterface</string>
    		<key>NSExtensionPointIdentifier</key>
    		<string>com.apple.usernotifications.content-extension</string>
    	</dict>
    </dict>
    </plist>
  XML

  FileUtils.mkdir_p(File.dirname(plist_path))
  File.write(plist_path, plist_content)
  plist_ref = group.new_file(plist_path)
  group.children.delete(plist_ref)
  group.children << plist_ref


  widget_target.add_system_framework('UserNotifications')
  widget_target.add_system_framework('UserNotificationsUI')

  source_dir = File.join(build_directory, 'SkillzNotificationContent')
  destination_dir = File.join(project_folder_path, 'SkillzNotificationContentExtension')
  FileUtils.mkdir_p(destination_dir)

  # Copy only specific extension files, excluding xcframework
  extension_files = [
    'NotificationViewController.h',
    'NotificationViewController.m',
    'Info.plist',
    'Base.lproj'
  ]

  extension_files.each do |file_name|
    source_file = File.join(source_dir, file_name)
    if File.exist?(source_file)
      if File.directory?(source_file)
        FileUtils.cp_r(source_file, destination_dir)
      else
        FileUtils.cp(source_file, destination_dir)
      end
    end
  end

  # Add copied files to the project
  Dir.glob("#{destination_dir}/**/*").each do |file|
    # Skip Info.plist (already handled above)
    next if File.basename(file) == "Info.plist"
    next if File.basename(file).end_with?('.meta')

    # Handle Assets.xcassets once
    if File.directory?(file) && File.basename(file) == "Assets.xcassets"
      file_ref = group.new_file(file)
      widget_target.resources_build_phase.add_file_reference(file_ref)
      next
    end

    # Skip contents of Assets.xcassets
    next if file.include?("Assets.xcassets/")

    unless File.directory?(file)
      file_ref = group.new_file(file)
      widget_target.add_file_references([file_ref])
    end
  end

  # Add CTNotificationContent.xcframework to extension target (link only, do not embed)
  xcframework_source_path = File.join(source_dir, 'CTNotificationContent.xcframework')
  xcframework_dest_path = File.join(destination_dir, 'CTNotificationContent.xcframework')

  if File.exist?(xcframework_source_path)
    puts "Adding CTNotificationContent.xcframework to extension target (link only)"

    # Copy xcframework to destination directory
    FileUtils.cp_r(xcframework_source_path, xcframework_dest_path)
    puts "Copied xcframework to #{xcframework_dest_path}"

    # Create single file reference for xcframework (shared between targets)
    xcframework_ref = group.new_file(xcframework_dest_path)

    # Add to frameworks build phase for linking only (Do not embed)
    frameworks_build_phase = widget_target.frameworks_build_phase
    framework_build_file = frameworks_build_phase.add_file_reference(xcframework_ref)

    puts "✅ CTNotificationContent.xcframework added to extension target (Do not embed)"
  else
    puts "⚠️ CTNotificationContent.xcframework not found at #{xcframework_source_path}"
    exit 1
  end

  # Add CTNotificationContent.xcframework to main project with "Embed and Sign"
  puts "Adding CTNotificationContent.xcframework to main project with Embed and Sign"

  # First, remove any existing CTNotificationContent.xcframework from main targets
  if main_app_target
    main_app_target.frameworks_build_phase.files.each do |build_file|
      next unless build_file.file_ref
      if build_file.file_ref.path&.include?('CTNotificationContent.xcframework')
        puts "Removing existing CTNotificationContent.xcframework from main app target"
        main_app_target.frameworks_build_phase.remove_build_file(build_file)
      end
    end

    # Remove from copy files build phases
    main_app_target.copy_files_build_phases.each do |copy_phase|
      copy_phase.files.each do |build_file|
        next unless build_file.file_ref
        if build_file.file_ref.path&.include?('CTNotificationContent.xcframework')
          puts "Removing existing CTNotificationContent.xcframework from main app copy phase"
          copy_phase.remove_build_file(build_file)
        end
      end
    end
  end

  # Remove from UnityFramework target
  unity_framework_target = project.targets.find { |t| t.name == 'UnityFramework' }
  if unity_framework_target
    unity_framework_target.frameworks_build_phase.files.each do |build_file|
      next unless build_file.file_ref
      if build_file.file_ref.path&.include?('CTNotificationContent.xcframework')
        puts "Removing existing CTNotificationContent.xcframework from UnityFramework target"
        unity_framework_target.frameworks_build_phase.remove_build_file(build_file)
      end
    end

    # Remove from copy files build phases
    unity_framework_target.copy_files_build_phases.each do |copy_phase|
      copy_phase.files.each do |build_file|
        next unless build_file.file_ref
        if build_file.file_ref.path&.include?('CTNotificationContent.xcframework')
          puts "Removing existing CTNotificationContent.xcframework from UnityFramework copy phase"
          copy_phase.remove_build_file(build_file)
        end
      end
    end
  end

  # Reuse the same file reference for main project (no duplicate reference creation)
  main_xcframework_ref = xcframework_ref

  # Remove any existing references to the original framework location
  project.main_group.children.each do |child|
    if child.respond_to?(:path) && child.path&.include?('Frameworks/Skillz/Internal/Build/iOS/IncludeInXcode/SkillzRichPush/SkillzNotificationContent/CTNotificationContent.xcframework')
      puts "Removing duplicate reference to original framework location: #{child.path}"
      project.main_group.children.delete(child)
    end
  end

  # Also check for any duplicate file references in the project
  project.files.each do |file_ref|
    if file_ref.path&.include?('CTNotificationContent.xcframework') && file_ref != xcframework_ref
      puts "Removing duplicate file reference: #{file_ref.path}"
      project.files.delete(file_ref)
    end
  end

  # Add to main app target frameworks build phase for linking
  if main_app_target
    main_app_target.frameworks_build_phase.add_file_reference(main_xcframework_ref)
    puts "Added CTNotificationContent.xcframework to main app target for linking"

    # Create or find "Embed Frameworks" copy files build phase for main app
    main_embed_frameworks_phase = main_app_target.copy_files_build_phases.find { |p| p.name == 'Embed Frameworks' }
    unless main_embed_frameworks_phase
      main_embed_frameworks_phase = project.new(Xcodeproj::Project::Object::PBXCopyFilesBuildPhase)
      main_embed_frameworks_phase.name = 'Embed Frameworks'
      main_embed_frameworks_phase.dst_subfolder_spec = '10'  # Frameworks
      main_embed_frameworks_phase.build_action_mask = '2147483647'
      main_embed_frameworks_phase.run_only_for_deployment_postprocessing = '0'
      main_app_target.build_phases << main_embed_frameworks_phase
    end

    # Add xcframework to main app embed phase with "Embed and Sign"
    main_embed_build_file = main_embed_frameworks_phase.add_file_reference(main_xcframework_ref)
    # Set correct attributes for "Embed and Sign" (CodeSignOnCopy only, no RemoveHeadersOnCopy)
    main_embed_build_file.settings = { 'ATTRIBUTES' => ['CodeSignOnCopy'] }

    puts "✅ CTNotificationContent.xcframework added to main app target with Embed and Sign"
  end

  # Note: Only add to main app target, not UnityFramework to avoid bundle identifier collision
  puts "✅ CTNotificationContent.xcframework added only to main app target to avoid conflicts"

  # Embed the .appex in main app
  unless main_app_target.nil?
    embed_phase = main_app_target.copy_files_build_phases.find { |p| p.name == 'Embed Foundation Extensions' }
    unless embed_phase
      embed_phase = project.new(Xcodeproj::Project::Object::PBXCopyFilesBuildPhase)
      embed_phase.name = 'Embed Foundation Extensions'
      embed_phase.dst_subfolder_spec = '13'
      embed_phase.build_action_mask = '2147483647'
      embed_phase.run_only_for_deployment_postprocessing = '0'
      main_app_target.build_phases << embed_phase
    end
    appex_build_file = embed_phase.files.find { |f| f.file_ref == appex_ref }
    unless appex_build_file
       # If the reference is not already added, add it and set attributes
       appex_build_file = embed_phase.add_file_reference(appex_ref)
     end

     # Set the attributes for the appex build file
     appex_build_file.settings = { 'ATTRIBUTES' => ['RemoveHeadersOnCopy'] }
    
  else
    puts "⚠️ Main app target '#{main_app_target_name}' not found."
  end

  # Add target dependency and proxy
  unless main_app_target.dependencies.any? { |d| d.target == widget_target }
    proxy = project.new(Xcodeproj::Project::Object::PBXContainerItemProxy)
    proxy.container_portal = project.root_object.uuid
    proxy.proxy_type = '1'
    proxy.remote_global_id_string = widget_target.uuid
    proxy.remote_info = widget_target.name

    dependency = project.new(Xcodeproj::Project::Object::PBXTargetDependency)
    dependency.target = widget_target
    dependency.target_proxy = proxy

    main_app_target.dependencies << dependency
  end
  
  unity_framework_target = project.targets.find { |t| t.name == 'UnityFramework' } # Change if your target has a different name

  if unity_framework_target
    widget_files = Dir.glob("#{destination_dir}/**/*.swift").map { |f| File.expand_path(f) }

    unity_framework_target.source_build_phase.files.each do |build_file|
      next unless build_file.file_ref
      file_path = File.expand_path(build_file.file_ref.real_path.to_s) rescue nil
      next unless file_path

      if widget_files.include?(file_path)
        puts "Removing #{file_path} from Unity framework target"
        unity_framework_target.source_build_phase.remove_build_file(build_file)
      end
    end
  end


  project.save
  puts "✅ Rich push Added '#{target_name}' added, linked, and embedded successfully."
  exit 0
rescue StandardError => e
  puts "❌ Error occurred: #{e}"
  puts e.backtrace.join("\n")
  exit 1
end