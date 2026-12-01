require 'xcodeproj'
require 'fileutils'
$stdout.sync = true

# The App Group the extension must share with the main app.
#
# Taken from the app's own entitlements rather than re-derived from the bundle
# id: a transferred title keeps the original publisher's group, so group.<bundle
# id> is a group that does not exist and the extension ends up talking to a
# container the app never reads. Mirrors the resolution in postprocess.sh and
# +[SKZCleverTapGroupManager resolvedAppGroupIdentifier].
def valid_app_group(candidate, project_bundle_id)
  return candidate if candidate =~ /\Agroup\.[A-Za-z0-9][A-Za-z0-9._-]*\z/

  # postprocess.sh rejects this value too, but under SKILLZ_APP_GROUP_STRICT=0 it
  # only warns and falls back to group.<bundle id>. Writing the bad value into the
  # extension's entitlements would then leave the app and the extension on
  # different groups with the build still green, so fall back to the same thing.
  puts "⚠️ App Group '#{candidate}' is not a valid App Group identifier; using group.#{project_bundle_id} to stay in step with postprocess.sh."
  "group.#{project_bundle_id}"
end

def resolve_app_group_id(project_folder_path, main_app_target, project_bundle_id)
  # Read every build configuration rather than stopping at the first. Debug and
  # Release can point at different entitlements files, and postprocess.sh reads
  # whichever configuration actually builds — so taking the first (usually Debug)
  # could entitle the extension from one file while the app publishes the other,
  # surfacing only on a Release archive.
  resolved_by_config = {}
  main_app_target&.build_configurations&.each do |config|
    relative_path = config.build_settings['CODE_SIGN_ENTITLEMENTS']
    next if relative_path.to_s.empty?

    # File.expand_path treats $(SRCROOT)/... as a literal relative path, so the
    # file is never found, the config is skipped, and this falls through to
    # group.<bundle id> -- while postprocess.sh reads the Xcode-EXPANDED setting
    # and resolves the real group. Silently entitling the extension to a
    # different group than the app publishes is the split this all exists to stop.
    relative_path = relative_path.to_s
                    .gsub(/\$[({](?:SRCROOT|PROJECT_DIR)[)}]\/?/, "#{project_folder_path}/")
    if relative_path.include?('$(') || relative_path.include?('${')
      puts "⚠️ CODE_SIGN_ENTITLEMENTS for #{config.name} has an unexpanded build setting (#{relative_path}); cannot resolve the App Group from it."
      next
    end

    entitlements_path = File.expand_path(relative_path, project_folder_path)
    next unless File.exist?(entitlements_path)

    groups = begin
      Xcodeproj::Plist.read_from_path(entitlements_path)['com.apple.security.application-groups']
    rescue StandardError => e
      puts "⚠️ Could not read #{entitlements_path}: #{e.message}"
      nil
    end
    next unless groups.is_a?(Array) && !groups.first.to_s.empty?

    # postprocess.sh expands build settings from the environment Xcode exports.
    # That environment does not exist at export time, so the bundle id is the only
    # one resolvable here; anything else is left for postprocess.sh to reject.
    resolved_by_config[config.name] =
      groups.first.to_s.gsub(/\$[({]PRODUCT_BUNDLE_IDENTIFIER(?::[^)}]*)?[)}]/, project_bundle_id.to_s)
  end

  # The override wins, but say so when it names a group the app does not declare:
  # postprocess.sh fails the build on exactly that, and this runs first.
  override = ENV['SKILLZ_APP_GROUP_IDENTIFIER'].to_s
             .gsub(/\$[({]PRODUCT_BUNDLE_IDENTIFIER(?::[^)}]*)?[)}]/, project_bundle_id.to_s)
  unless override.empty?
    declared = resolved_by_config.values.uniq
    unless declared.empty? || declared.include?(override)
      puts "⚠️ SKILLZ_APP_GROUP_IDENTIFIER is #{override}, which the app does not declare (#{declared.join(', ')})."
      puts "⚠️ postprocess.sh will fail the build unless that group is added to the App Groups capability."
    end
    puts "App Group: #{override} (from SKILLZ_APP_GROUP_IDENTIFIER)"
    return valid_app_group(override, project_bundle_id)
  end

  unless resolved_by_config.empty?
    if resolved_by_config.values.uniq.length > 1
      puts "⚠️ Build configurations declare different App Groups: #{resolved_by_config.inspect}"
      puts "⚠️ Using the Release value. Set SKILLZ_APP_GROUP_IDENTIFIER to be explicit."
    end
    chosen = resolved_by_config['Release'] || resolved_by_config.values.first
    puts "App Group: #{chosen} (from the main app's entitlements)"
    return valid_app_group(chosen, project_bundle_id)
  end

  # No capability configured on the app yet. postprocess.sh creates this same
  # group at build time, so the two still agree.
  puts "App Group: group.#{project_bundle_id} (main app declares none; using the default)"
  "group.#{project_bundle_id}"
end

# Helper function to verify signature files are preserved after copying/extracting
def verify_signatures_preserved(source_path, dest_path)
  return unless File.exist?(source_path) && File.exist?(dest_path)

  puts "Verifying signature files are preserved..."

  # Find all framework directories in source
  source_frameworks = Dir.glob(File.join(source_path, '**/SDWebImage.framework')).select { |p| File.directory?(p) }

  source_frameworks.each do |source_framework|
    # Get relative path from xcframework root
    rel_path = source_framework.sub(source_path + '/', '')
    dest_framework = File.join(dest_path, rel_path)

    source_sig = File.join(source_framework, '.signature')
    dest_sig = File.join(dest_framework, '.signature')

    if File.exist?(source_sig)
      if File.exist?(dest_sig)
        # Compare file sizes and content to ensure they match
        source_size = File.size(source_sig)
        dest_size = File.size(dest_sig)

        if source_size == dest_size
          # Also compare content to be sure
          source_content = File.read(source_sig)
          dest_content = File.read(dest_sig)

          if source_content == dest_content
            puts "✅ Signature preserved: #{rel_path}"
          else
            puts "⚠️ Signature content mismatch for #{rel_path}, copying original..."
            copy_signature_file(source_sig, dest_sig)
          end
        else
          puts "⚠️ Signature size mismatch for #{rel_path}, copying original..."
          copy_signature_file(source_sig, dest_sig)
        end
      else
        puts "⚠️ Signature missing in destination for #{rel_path}, copying from source..."
        copy_signature_file(source_sig, dest_sig)
      end
    else
      puts "⚠️ No signature found in source: #{rel_path}"
    end
  end
end

# Helper function to verify signatures in extracted xcframework (from zip)
def verify_extracted_signatures(xcframework_path)
  puts "Verifying signature files in extracted xcframework..."

  # Find all framework directories in the extracted xcframework
  framework_paths = Dir.glob(File.join(xcframework_path, '**/SDWebImage.framework')).select { |p| File.directory?(p) }

  framework_paths.each do |framework_path|
    signature_path = File.join(framework_path, '.signature')
    binary_path = File.join(framework_path, 'SDWebImage')

    if File.exist?(binary_path)
      if File.exist?(signature_path)
        puts "✅ Signature found: #{File.basename(File.dirname(framework_path))}/#{File.basename(framework_path)}"
      else
        puts "⚠️ Missing signature file for #{File.basename(File.dirname(framework_path))}/#{File.basename(framework_path)}"
        puts "   Note: Signatures should be included in the zip file. If missing, contact SDK vendor."
      end
    end
  end

  if framework_paths.empty?
    puts "⚠️ No SDWebImage.framework directories found in extracted xcframework"
  end
end

# Helper function to copy signature file preserving all attributes
def copy_signature_file(source, dest)
  # Ensure destination directory exists
  FileUtils.mkdir_p(File.dirname(dest))

  # Use ditto or cp -p to preserve extended attributes
  if system("which ditto > /dev/null 2>&1")
    system("ditto '#{source}' '#{dest}'")
  else
    system("cp -p '#{source}' '#{dest}'") || FileUtils.cp(source, dest, preserve: true)
  end

  # Also preserve extended attributes if they exist
  if system("which xattr > /dev/null 2>&1")
    # Get all extended attributes from source
    attrs = `xattr -l '#{source}' 2>/dev/null`.strip
    unless attrs.empty?
      # Copy extended attributes
      system("xattr -wx com.apple.quarantine \"$(xattr -p com.apple.quarantine '#{source}' 2>/dev/null)\" '#{dest}' 2>/dev/null") if system("xattr -p com.apple.quarantine '#{source}' > /dev/null 2>&1")
    end
  end
end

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
  target_name = 'SkillzNotificationServiceExtension'
  platform = :ios
  deployment_target = '10.0'
  plist_path = File.join(project_folder_path, 'SkillzNotificationServiceExtension/Info.plist')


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
      config.build_settings['PROVISIONING_PROFILE_SPECIFIER'] = "#{PROVISIONING_PROFILE_SPECIFIER} Service Extension"
    end

    config.build_settings['PRODUCT_BUNDLE_IDENTIFIER'] = "#{project_bundle_id}.#{target_name}"
    config.build_settings['TARGETED_DEVICE_FAMILY'] = '1,2'
    config.build_settings['INFOPLIST_FILE'] = plist_path
    config.build_settings['CURRENT_PROJECT_VERSION'] = '1'
    config.build_settings['GENERATE_INFOPLIST_FILE'] = 'YES'
    config.build_settings['INFOPLIST_KEY_CFBundleDisplayName'] = 'SkillzNotificationServiceExtension'
    config.build_settings['INFOPLIST_KEY_NSHumanReadableCopyright'] = ''
    config.build_settings['LD_RUNPATH_SEARCH_PATHS'] = [
      '$(inherited)',
      '@executable_path/Frameworks',
      '@executable_path/../../Frameworks'
    ]
    config.build_settings['HEADER_SEARCH_PATHS'] = [
      '$(inherited)',
      '$(SRCROOT)',
      '$(SRCROOT)/Frameworks/Skillz/Internal/Build/iOS/IncludeInXcode/SkillzRichPush/SkillzNotificationService'
    ]
    config.build_settings['FRAMEWORK_SEARCH_PATHS'] = [
      '$(inherited)',
      '$(SRCROOT)',
      '$(SRCROOT)/Frameworks/Skillz/Internal/Build/iOS/IncludeInXcode/SkillzRichPush/SkillzNotificationService'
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
  <key>CFBundleDevelopmentRegion</key>
  <string>en</string>
  <key>CFBundleDisplayName</key>
  <string>NotificationService</string>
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
    <key>NSExtensionPointIdentifier</key>
    <string>com.apple.usernotifications.service</string>
    <key>NSExtensionPrincipalClass</key>
    <string>CTNotificationServiceExtension</string>
  </dict>
</dict>
</plist>

  XML

  FileUtils.mkdir_p(File.dirname(plist_path))
  File.write(plist_path, plist_content)
  plist_ref = group.new_file(plist_path)
  group.children.delete(plist_ref)
  group.children << plist_ref


  source_dir = File.join(build_directory, 'SkillzNotificationService')
  destination_dir = File.join(project_folder_path, 'SkillzNotificationServiceExtension')
  FileUtils.mkdir_p(destination_dir)

  # Copy only specific extension files, excluding frameworks
  extension_files = [
    'NotificationService.h',
    'NotificationService.m',
    'SKZCleverTapExtensionGroupManager.h',
    'SKZCleverTapExtensionGroupManager.m',
    'Info.plist'
  ]

  extension_files.each do |file_name|
    source_file = File.join(source_dir, file_name)
    if File.exist?(source_file)
      FileUtils.cp(source_file, destination_dir)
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

  # Add SDWebImage.xcframework to extension target (link only, do not embed)
  # Check for zip file first, then fallback to xcframework directory
  sdwebimage_zip_source_path = File.join(source_dir, 'SDWebImage.xcframework.zip')
  sdwebimage_framework_source_path = File.join(source_dir, 'SDWebImage.xcframework')
  sdwebimage_framework_dest_path = File.join(destination_dir, 'SDWebImage.xcframework')

  extracted_from_zip = false

  if File.exist?(sdwebimage_zip_source_path)
    puts "Found SDWebImage.xcframework.zip, extracting with preserved attributes..."
    extracted_from_zip = true

    # Remove destination if it exists
    FileUtils.rm_rf(sdwebimage_framework_dest_path) if File.exist?(sdwebimage_framework_dest_path)

    # Extract zip file preserving extended attributes using ditto (best for macOS)
    if system("which ditto > /dev/null 2>&1")
      # ditto can extract zip files and preserve extended attributes
      # -x: extract, -k: keep zip structure
      exit_code = system("ditto -x -k '#{sdwebimage_zip_source_path}' '#{destination_dir}'")
      unless exit_code
        puts "⚠️ ditto extraction failed, trying unzip..."
        # Fallback to unzip
        system("cd '#{destination_dir}' && unzip -q '#{sdwebimage_zip_source_path}'")
      end
    else
      # Fallback to unzip
      system("cd '#{destination_dir}' && unzip -q '#{sdwebimage_zip_source_path}'")
    end

    unless File.exist?(sdwebimage_framework_dest_path)
      puts "❌ Failed to extract SDWebImage.xcframework from zip"
      exit 1
    end

    puts "✅ Extracted SDWebImage.xcframework from zip to #{sdwebimage_framework_dest_path}"

  elsif File.exist?(sdwebimage_framework_source_path)
    puts "Adding SDWebImage.xcframework to extension target (link only)"

    # Copy framework to destination directory, preserving all attributes
    puts "Copying SDWebImage.xcframework with preserved attributes..."

    # Remove destination if it exists to ensure clean copy
    FileUtils.rm_rf(sdwebimage_framework_dest_path) if File.exist?(sdwebimage_framework_dest_path)

    if system("which ditto > /dev/null 2>&1")
      # ditto preserves extended attributes and resource forks, critical for signature validation
      exit_code = system("ditto '#{sdwebimage_framework_source_path}' '#{sdwebimage_framework_dest_path}'")
      unless exit_code
        puts "⚠️ ditto failed, falling back to cp..."
        system("cp -R -p '#{sdwebimage_framework_source_path}' '#{sdwebimage_framework_dest_path}'") || FileUtils.cp_r(sdwebimage_framework_source_path, sdwebimage_framework_dest_path)
      end
    else
      # Fallback: use cp with preserve flags
      system("cp -R -p '#{sdwebimage_framework_source_path}' '#{sdwebimage_framework_dest_path}'") || FileUtils.cp_r(sdwebimage_framework_source_path, sdwebimage_framework_dest_path)
    end

    puts "Copied SDWebImage.xcframework to #{sdwebimage_framework_dest_path}"
  else
    puts "⚠️ SDWebImage.xcframework or SDWebImage.xcframework.zip not found at #{source_dir}"
    exit 1
  end

  # Verify signature files are preserved after extraction/copy
  if File.exist?(sdwebimage_framework_dest_path)
    # If we extracted from zip, verify signatures exist in extracted framework
    # If we copied from directory, verify against source
    if extracted_from_zip
      verify_extracted_signatures(sdwebimage_framework_dest_path)
    elsif File.exist?(sdwebimage_framework_source_path)
      verify_signatures_preserved(sdwebimage_framework_source_path, sdwebimage_framework_dest_path)
    end

    # Create single file reference for framework (shared between targets)
    sdwebimage_framework_ref = group.new_file(sdwebimage_framework_dest_path)

    # Add to frameworks build phase for linking only (Do not embed)
    frameworks_build_phase = widget_target.frameworks_build_phase
    framework_build_file = frameworks_build_phase.add_file_reference(sdwebimage_framework_ref)

    puts "✅ SDWebImage.xcframework added to extension target (Do not embed)"
  end

  # Add CleverTapSDK.xcframework to extension target (link only, do not embed)
  cleverTap_framework_source_path = File.join(source_dir, 'CleverTapSDK.xcframework')
  cleverTap_framework_dest_path = File.join(destination_dir, 'CleverTapSDK.xcframework')

  if File.exist?(cleverTap_framework_source_path)
    puts "Adding CleverTapSDK.xcframework to extension target (link only)"

    # Copy framework to destination directory
    FileUtils.cp_r(cleverTap_framework_source_path, cleverTap_framework_dest_path)
    puts "Copied CleverTapSDK.xcframework to #{cleverTap_framework_dest_path}"

    # Create single file reference for framework (shared between targets)
    cleverTap_framework_ref = group.new_file(cleverTap_framework_dest_path)

    # Add to frameworks build phase for linking only (Do not embed)
    frameworks_build_phase = widget_target.frameworks_build_phase
    framework_build_file = frameworks_build_phase.add_file_reference(cleverTap_framework_ref)

    puts "✅ CleverTapSDK.xcframework added to extension target (Do not embed)"
  else
    puts "⚠️ CleverTapSDK.xcframework not found at #{cleverTap_framework_source_path}"
    exit 1
  end

  # Add SDWebImage.xcframework to main project with "Embed and Sign"
  puts "Adding SDWebImage.xcframework to main project with Embed and Sign"

  # First, remove any existing SDWebImage.xcframework from main targets
  if main_app_target
    main_app_target.frameworks_build_phase.files.each do |build_file|
      next unless build_file.file_ref
      if build_file.file_ref.path&.include?('SDWebImage.xcframework')
        puts "Removing existing SDWebImage.xcframework from main app target"
        main_app_target.frameworks_build_phase.remove_build_file(build_file)
      end
    end

    # Remove from copy files build phases
    main_app_target.copy_files_build_phases.each do |copy_phase|
      copy_phase.files.each do |build_file|
        next unless build_file.file_ref
        if build_file.file_ref.path&.include?('SDWebImage.xcframework')
          puts "Removing existing SDWebImage.xcframework from main app copy phase"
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
      if build_file.file_ref.path&.include?('SDWebImage.xcframework')
        puts "Removing existing SDWebImage.xcframework from UnityFramework target"
        unity_framework_target.frameworks_build_phase.remove_build_file(build_file)
      end
    end

    # Remove from copy files build phases
    unity_framework_target.copy_files_build_phases.each do |copy_phase|
      copy_phase.files.each do |build_file|
        next unless build_file.file_ref
        if build_file.file_ref.path&.include?('SDWebImage.xcframework')
          puts "Removing existing SDWebImage.xcframework from UnityFramework copy phase"
          copy_phase.remove_build_file(build_file)
        end
      end
    end
  end

  # Reuse the same file reference for main project (no duplicate reference creation)
  main_sdwebimage_framework_ref = sdwebimage_framework_ref

  # Remove any existing references to original framework locations
  project.main_group.children.each do |child|
    if child.respond_to?(:path) && child.path&.include?('SDWebImage.xcframework')
      puts "Removing duplicate reference to original framework location: #{child.path}"
      project.main_group.children.delete(child)
    end
  end

  # Also check for any duplicate file references in the project
  project.files.each do |file_ref|
    if file_ref.path&.include?('SDWebImage.xcframework') && file_ref != sdwebimage_framework_ref
      puts "Removing duplicate file reference: #{file_ref.path}"
      project.files.delete(file_ref)
    end
  end

  # Add to main app target frameworks build phase for linking
  if main_app_target
    main_app_target.frameworks_build_phase.add_file_reference(main_sdwebimage_framework_ref)
    puts "Added SDWebImage.xcframework to main app target for linking"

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

    # Add framework to main app embed phase with "Embed and Sign"
    main_embed_build_file = main_embed_frameworks_phase.add_file_reference(main_sdwebimage_framework_ref)
    # Set correct attributes for "Embed and Sign" (CodeSignOnCopy only, no RemoveHeadersOnCopy)
    main_embed_build_file.settings = { 'ATTRIBUTES' => ['CodeSignOnCopy'] }

    puts "✅ SDWebImage.xcframework added to main app target with Embed and Sign"
  end

  # Add CleverTapSDK.xcframework to main project with "Embed and Sign"
  puts "Adding CleverTapSDK.xcframework to main project with Embed and Sign"

  # First, remove any existing CleverTapSDK.xcframework from main targets
  if main_app_target
    main_app_target.frameworks_build_phase.files.each do |build_file|
      next unless build_file.file_ref
      if build_file.file_ref.path&.include?('CleverTapSDK.xcframework')
        puts "Removing existing CleverTapSDK.xcframework from main app target"
        main_app_target.frameworks_build_phase.remove_build_file(build_file)
      end
    end

    # Remove from copy files build phases
    main_app_target.copy_files_build_phases.each do |copy_phase|
      copy_phase.files.each do |build_file|
        next unless build_file.file_ref
        if build_file.file_ref.path&.include?('CleverTapSDK.xcframework')
          puts "Removing existing CleverTapSDK.xcframework from main app copy phase"
          copy_phase.remove_build_file(build_file)
        end
      end
    end
  end

  # Remove from UnityFramework target
  if unity_framework_target
    unity_framework_target.frameworks_build_phase.files.each do |build_file|
      next unless build_file.file_ref
      if build_file.file_ref.path&.include?('CleverTapSDK.xcframework')
        puts "Removing existing CleverTapSDK.xcframework from UnityFramework target"
        unity_framework_target.frameworks_build_phase.remove_build_file(build_file)
      end
    end

    # Remove from copy files build phases
    unity_framework_target.copy_files_build_phases.each do |copy_phase|
      copy_phase.files.each do |build_file|
        next unless build_file.file_ref
        if build_file.file_ref.path&.include?('CleverTapSDK.xcframework')
          puts "Removing existing CleverTapSDK.xcframework from UnityFramework copy phase"
          copy_phase.remove_build_file(build_file)
        end
      end
    end
  end

  # Reuse the same file reference for main project (no duplicate reference creation)
  main_cleverTap_framework_ref = cleverTap_framework_ref

  # Remove any existing references to original framework locations
  project.main_group.children.each do |child|
    if child.respond_to?(:path) && child.path&.include?('CleverTapSDK.xcframework')
      puts "Removing duplicate reference to original framework location: #{child.path}"
      project.main_group.children.delete(child)
    end
  end

  # Also check for any duplicate file references in the project
  project.files.each do |file_ref|
    if file_ref.path&.include?('CleverTapSDK.xcframework') && file_ref != cleverTap_framework_ref
      puts "Removing duplicate file reference: #{file_ref.path}"
      project.files.delete(file_ref)
    end
  end

  # Add to main app target frameworks build phase for linking
  if main_app_target
    main_app_target.frameworks_build_phase.add_file_reference(main_cleverTap_framework_ref)
    puts "Added CleverTapSDK.xcframework to main app target for linking"

    # Add framework to main app embed phase with "Embed and Sign"
    main_embed_build_file = main_embed_frameworks_phase.add_file_reference(main_cleverTap_framework_ref)
    # Set correct attributes for "Embed and Sign" (CodeSignOnCopy only, no RemoveHeadersOnCopy)
    main_embed_build_file.settings = { 'ATTRIBUTES' => ['CodeSignOnCopy'] }

    puts "✅ CleverTapSDK.xcframework added to main app target with Embed and Sign"
  end

  # Note: Only add to main app target, not UnityFramework to avoid bundle identifier collision
  puts "✅ SDWebImage.xcframework and CleverTapSDK.xcframework added only to main app target to avoid conflicts"

  # --- Add App Group Capability to the extension target ---
  entitlements_path = File.join(project_folder_path, 'SkillzNotificationServiceExtension/SkillzNotificationServiceExtension.entitlements')
  app_group_id = resolve_app_group_id(project_folder_path, main_app_target, project_bundle_id)

  # Create entitlements plist
  entitlements_content = <<~XML
    <?xml version="1.0" encoding="UTF-8"?>
    <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
    <plist version="1.0">
    <dict>
      <key>com.apple.security.application-groups</key>
      <array>
        <string>#{app_group_id}</string>
      </array>
    </dict>
    </plist>
  XML

  File.write(entitlements_path, entitlements_content)

  # Add entitlements file to the extension target build settings
  widget_target.build_configurations.each do |config|
    config.build_settings['CODE_SIGN_ENTITLEMENTS'] = entitlements_path
  end

  # Add the entitlements file to the Xcode project group
  entitlements_ref = group.new_file(entitlements_path)
  group.children.delete(entitlements_ref)
  group.children << entitlements_ref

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
