#if UNITY_EDITOR && UNITY_IOS
using UnityEngine;
using ActualUnityEditor = UnityEditor;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Google;

namespace SkillzSDK.Internal.Build.iOS
{
	using ActualUnityEditor.SKZXCodeEditor;
	using SkillzSDK.Settings;
	using ActualUnityEditor.iOS.Xcode;

	//Disable warnings about code blocks that will never be reached.
#pragma warning disable 162, 429

	public static class SkillzPostProcessBuild
	{
		//The following public static fields can be modified for developers that want to automate their Unity builds.
		//Otherwise, some dialogs will appear at the end of every new/replace build.

		/// <summary>
		/// If this is true, then this class's static fields will be used instead of prompting the developer at build time.
		/// <summary>
		private const bool AutoBuild_On = false;

		/// <summary>
		/// Whether this is a portrait game. Only used if "AutoBuild_Use" is true.
		/// </summary>
		private const bool AutoBuild_IsPortrait = false;
		/// <summary>
		/// The full path of the "SkillzSDK-iOS.embeddedframework" folder that came with the downloaded Skillz SDK.
		/// Only used if "AutoBuild_Use" is true.
		/// </summary>
		private const string AutoBuild_SkillzPath = "/Users/myUsername/Downloads/sdk_ios_10.1.19/Skillz.framework";

		/// <summary>
		/// A file with this name is used to track whether a build is appending or replacing.
		/// </summary>
		private const string checkAppendFileName = ".skillzTouch";

		private static void PrePodInstall_iOS(ActualUnityEditor.BuildTarget build, string path)
		{
			if (build == ActualUnityEditor.BuildTarget.iOS)
			{
				string checkAppendFilePath = Path.Combine(path, checkAppendFileName);
				if (File.Exists(checkAppendFilePath))
				{
					return;
				}

				// Integrate Rich Push Media and Live Activity BEFORE pod install
				// These methods add new Xcode targets that need pod dependencies
				if (!SkillzSettings.Instance.DisableExtension)
				{
					IntegrateLiveActivity(build, path);
					IntegrateRichPushMedia(build, path);
				}
			}
		}

		[ActualUnityEditor.Callbacks.PostProcessBuildAttribute(45)] // fires right before pod install
		public static void PostProcessBuild_iOS(ActualUnityEditor.BuildTarget build, string path)
		{
			if (build == ActualUnityEditor.BuildTarget.iOS)
			{
				PrePodInstall_iOS(build, path);

				var fileName = path + "/Podfile";
				List<string> txtLines = File.ReadAllLines(fileName).ToList();

				var mainTargetLine = "target 'Unity-iPhone' do";
				var scriptLine1 = "  script_phase :name => 'Skillz Postprocess', :script => 'if [ -e \"${BUILT_PRODUCTS_DIR}/${FRAMEWORKS_FOLDER_PATH}/Skillz.framework/postprocess.sh\" ]; then";
				var scriptLine2 = "    /bin/sh \"${BUILT_PRODUCTS_DIR}/${FRAMEWORKS_FOLDER_PATH}/Skillz.framework/postprocess.sh\"";
				var scriptLine3 = "  fi'";

				txtLines.Insert(txtLines.IndexOf(mainTargetLine) + 1, scriptLine3); // insert lines backwards
				txtLines.Insert(txtLines.IndexOf(mainTargetLine) + 1, scriptLine2);
				txtLines.Insert(txtLines.IndexOf(mainTargetLine) + 1, scriptLine1);

				// Nest extension targets inside Unity-iPhone do...end (required by CocoaPods 1.16+)
				if (!SkillzSettings.Instance.DisableExtension)
				{
					int lastEnd = txtLines.LastIndexOf("end");
					txtLines.InsertRange(lastEnd, new List<string> {
						"  target 'SkillzNotificationServiceExtension' do",
						"    inherit! :search_paths",
						"    pod 'CTNotificationService'",
						"  end",
					});
				}

				txtLines.Add("post_install do |installer|");
				txtLines.Add("  installer.pods_project.build_configurations.each do |config|");
				txtLines.Add("    config.build_settings['EXCLUDED_ARCHS[sdk=iphonesimulator*]'] = 'arm64'");
				txtLines.Add("    config.build_settings['ARCHS'] = 'arm64'");
				txtLines.Add("    config.build_settings['ENABLE_BITCODE'] = 'NO'");
				txtLines.Add("  end");
				txtLines.Add("  # The NSE must not link Skillz.framework: its @executable_path install name");
				txtLines.Add("  # cannot resolve inside an .appex, so dyld kills the extension at launch.");
				txtLines.Add("  installer.aggregate_targets.each do |aggregate_target|");
				txtLines.Add("    next unless aggregate_target.name.include?('SkillzNotificationServiceExtension')");
				txtLines.Add("    aggregate_target.xcconfigs.each do |config_name, config_file|");
				txtLines.Add("      removed = config_file.other_linker_flags[:frameworks].delete?('Skillz')");
				txtLines.Add("      removed = config_file.other_linker_flags[:weak_frameworks].delete?('Skillz') || removed");
				txtLines.Add("      next unless removed");
				txtLines.Add("      config_file.save_as(aggregate_target.xcconfig_path(config_name))");
				txtLines.Add("      puts \"[Skillz] Removed Skillz.framework linkage from #{aggregate_target.name} (#{config_name})\"");
				txtLines.Add("    end");
				txtLines.Add("  end");
				txtLines.Add("end");

				txtLines.Add("# This podfile has been modified by the Skillz export");

				File.WriteAllLines(fileName, txtLines);
			}

		}

		// Priority 9100: runs after OnPostProcessBuild (9090) which calls XCProject.Save() and strips
		// PBXTargetDependency objects. CocoaPods 1.16+ requires these to find extension host targets.
		[ActualUnityEditor.Callbacks.PostProcessBuildAttribute(9100)]
		public static void AddExtensionTargetDependenciesPostProcess(ActualUnityEditor.BuildTarget build, string path)
		{
			if (build != ActualUnityEditor.BuildTarget.iOS) return;

			string projPath = ActualUnityEditor.iOS.Xcode.PBXProject.GetPBXProjectPath(path);
			var proj = new ActualUnityEditor.iOS.Xcode.PBXProject();
			proj.ReadFromFile(projPath);

			string mainGuid = proj.GetUnityMainTargetGuid();
			string fwGuid = proj.GetUnityFrameworkTargetGuid();
			if (!string.IsNullOrEmpty(fwGuid))
				proj.AddTargetDependency(mainGuid, fwGuid);

			foreach (string name in new[] { "SkillzWidgetExtension", "SkillzNotificationServiceExtension", "SkillzNotificationContentExtension" })
			{
				string guid = proj.TargetGuidByName(name);
				if (!string.IsNullOrEmpty(guid))
					proj.AddTargetDependency(mainGuid, guid);
			}

			proj.WriteToFile(projPath);
			Debug.Log("[Skillz] Extension target dependencies written (CocoaPods 1.16+ fix)");
		}

		[ActualUnityEditor.Callbacks.PostProcessBuild(9090)]
		public static void OnPostProcessBuild(ActualUnityEditor.BuildTarget build, string path)
		{
			//Make sure this build is for iOS.
			//Unity 4 uses 'iPhone' for the enum value; Unity 5 changes it to 'iOS'.
			if (build.ToString() != "iPhone" && build.ToString() != "iOS")
			{
				UnityEngine.Debug.LogWarning("Skillz cannot be set up for a platform other than iOS.");
				return;
			}
			if (Application.platform != RuntimePlatform.OSXEditor)
			{
				UnityEngine.Debug.LogError("Skillz cannot be set up for XCode automatically on a platform other than OSX.");
				return;
			}

			//Get whether this is an append build by checking whether a custom file has already been created.
			//If it is, then nothing needs to be modified.
			string checkAppendFilePath = Path.Combine(path, checkAppendFileName);
			FileInfo checkAppend = new FileInfo(checkAppendFilePath);
			if (checkAppend.Exists)
			{
				return;
			}

			checkAppend.Create().Close();

			//Set up XCode project settings.
			var xcodeProjectPath = Path.Combine(path, "Unity-iPhone.xcodeproj/project.pbxproj");
			Debug.Log($"Loading the XCode project at '{xcodeProjectPath}'");

			try
			{
				using (var xcodeProjectSettings = XcodeProjectSettings.Load(xcodeProjectPath))
				{
					xcodeProjectSettings.DisableBitcode();
					xcodeProjectSettings.ModifyMiscellaneous();
					xcodeProjectSettings.AddFrameworks();
				}
			}
			catch (System.Exception)
			{
				UnityEngine.Debug.LogError("Skillz automated XCode editing failed!");
			}
#if UNITY_2019_3_OR_NEWER
			ActualUnityEditor.iOS.Xcode.PBXProject pbProject = new ActualUnityEditor.iOS.Xcode.PBXProject();
			pbProject.ReadFromString(File.ReadAllText(xcodeProjectPath));
			if (pbProject != null)
			{
				// We need to add the UnityFramework.framework to the "Link Binary with Libraries" step for the main target.
				// Without this, Skillz won't be able to find the game's app delegate
				string mainTarget = pbProject.GetUnityMainTargetGuid();
				pbProject.AddFrameworkToProject(mainTarget, "UnityFramework.framework", false);
			}
#endif // UNITY_2019_3_OR_NEWER
			AddOrientationValueToSkillzFrameworkInfoPlist(path);
			XCProject project = new XCProject(path);
			if (project != null)
			{
				//Unity_4 doesn't exist so we check for Unity 5 defines.  Unity 6 is used for futureproofing.
#if !UNITY_5 && !UNITY_6
				project.AddFile(Path.Combine(Application.dataPath, "Skillz", "Internal", "Build", "iOS", "IncludeInXcode", "Skillz+Unity.mm"));
				SetAllowSkillzExit(Path.Combine(path, "Libraries", "Skillz", "Internal", "Build", "iOS", "IncludeInXcode", "Skillz+Unity.mm"));
				SetGameHasSyncBot(Path.Combine(path, "Libraries", "Skillz", "Internal", "Build", "iOS", "IncludeInXcode", "Skillz+Unity.mm"));
#endif // !UNITY_5 && !UNITY_6
                AddTimestamp(path);
				project.Save();
				
				// Note: Live Activity and Rich Push Media integration now happens in PrePodInstall_iOS (priority 40)
				// before pod install runs, to ensure new targets are added to Xcode project before Podfile is processed
				if (SkillzSettings.Instance.DisableExtension)
				{
					Debug.Log("[Skillz] Live Activity and notification extension integration disabled by settings.");
				}

				// Always add notification sounds to main project (independent of notification extension flag)
				ActualUnityEditor.iOS.Xcode.PBXProject pbxProject = new ActualUnityEditor.iOS.Xcode.PBXProject();
				pbxProject.ReadFromString(File.ReadAllText(xcodeProjectPath));
				if (pbxProject != null)
				{
					AddNotificationSoundsToMainProject(pbxProject, path);
				}

				IntegrateAppLovinQualityService(build, path);
			}
			else
			{
				UnityEngine.Debug.LogError("Skillz automated XCode export failed!");
				return;
			}

		}

		public static void AddNotificationSoundsToMainProject(ActualUnityEditor.iOS.Xcode.PBXProject xcodeProject, string projectPath)
            {
                Debug.Log("Adding notification sounds to main project...");

                string mainTarget = xcodeProject.GetUnityMainTargetGuid();
                // First try the Unity project location
                string soundsSourceDir = Path.Combine(Application.dataPath, "Skillz", "Internal", "Build", "iOS", "IncludeInXcode", "SkillzNotificationSounds");

                // If not found, try the exported location in the iOS build
                if (!Directory.Exists(soundsSourceDir))
                {
                    soundsSourceDir = Path.Combine(projectPath, "Libraries", "Skillz", "Internal", "Build", "iOS", "IncludeInXcode", "SkillzNotificationSounds");
                }

                if (!Directory.Exists(soundsSourceDir))
                {
                    Debug.LogWarning($"[AddNotificationSounds] Sounds directory not found at: {soundsSourceDir}");
                    return;
                }

                // Get all audio files from the sounds directory
                string[] audioFiles = Directory.GetFiles(soundsSourceDir, "*.*", SearchOption.AllDirectories)
                    .Where(file => Path.GetExtension(file).ToLower() == ".wav" ||
                                   Path.GetExtension(file).ToLower() == ".mp3" ||
                                   Path.GetExtension(file).ToLower() == ".m4a" ||
                                   Path.GetExtension(file).ToLower() == ".aiff" ||
                                   Path.GetExtension(file).ToLower() == ".aif")
                    .ToArray();

                Debug.Log($"[AddNotificationSounds] Found {audioFiles.Length} audio files to add to main project");

                foreach (string audioFile in audioFiles)
                {
                    string fileName = Path.GetFileName(audioFile);
                    string relativePath = Path.GetRelativePath(projectPath, audioFile);

                    Debug.Log($"[AddNotificationSounds] Adding audio file: {fileName}");

                    // Add file to the project
                    string fileGuid = xcodeProject.AddFile(relativePath, relativePath, PBXSourceTree.Source);

                    // Add to main target's resources build phase
                    xcodeProject.AddFileToBuild(mainTarget, fileGuid);

                    Debug.Log($"[AddNotificationSounds] ✅ Added {fileName} to main project resources");
                }

                Debug.Log($"[AddNotificationSounds] ✅ Successfully added {audioFiles.Length} notification sounds to main project");
            }

		private static void IntegrateLiveActivity(ActualUnityEditor.BuildTarget build, string path)
        {
			if (build == ActualUnityEditor.BuildTarget.iOS)
			{
				//Modifying project to add Live Activity Extension
				string projectFilePath = Path.Combine(path, "Unity-iPhone.xcodeproj");
				string frameworkScriptPath = Path.Combine(Application.dataPath, "Skillz", "Internal", "Build", "iOS", "IncludeInXcode", "SkillzLiveActivity", "add_target.rb");
				string builtProductsDir = Path.Combine(Application.dataPath, "Skillz", "Internal", "Build", "iOS", "IncludeInXcode", "SkillzLiveActivity");
				string mainAppTargetName = "Unity-iPhone"; // typically the Unity default
				string bundleId = ActualUnityEditor.PlayerSettings.GetApplicationIdentifier(ActualUnityEditor.BuildTargetGroup.iOS);


				if (!File.Exists(frameworkScriptPath))
				{
					Debug.LogError("Skillz Live Activity script not found.");
					return;
				}

				var process = new System.Diagnostics.Process
				{
					StartInfo = new System.Diagnostics.ProcessStartInfo
					{
						FileName = "/usr/bin/ruby",
						Arguments = $"\"{frameworkScriptPath}\"",
						UseShellExecute = false,
						RedirectStandardOutput = true,
						RedirectStandardError = true
					}
				};
				// Set required environment variables for the Ruby script
				process.StartInfo.EnvironmentVariables["PROJECT_FILE_PATH"] = projectFilePath;
				process.StartInfo.EnvironmentVariables["BUILT_PRODUCTS_DIR"] = builtProductsDir;
				process.StartInfo.EnvironmentVariables["TARGET_NAME"] = mainAppTargetName;
				process.StartInfo.EnvironmentVariables["PROJECT_FOLDER_PATH"] = path;
				process.StartInfo.EnvironmentVariables["BUNDLE_ID"] = bundleId;
				process.StartInfo.EnvironmentVariables["PROVISIONING_PROFILE_SPECIFIER"] = ActualUnityEditor.PlayerSettings.iOS.iOSManualProvisioningProfileID + " Widget";

				process.Start();
				string output = process.StandardOutput.ReadToEnd();
				string error = process.StandardError.ReadToEnd();
				process.WaitForExit();
				Debug.Log("Skillz widget script output:\n" + output);

				//Adding NSSupportsLiveActivities to the main project info.plist
				string plistPath = Path.Combine(path, "Info.plist");
				ActualUnityEditor.iOS.Xcode.PlistDocument plist = new PlistDocument();
				plist.ReadFromFile(plistPath);
				PlistElementDict rootDict = plist.root;
				rootDict.SetBoolean("NSSupportsLiveActivities", true);
				plist.WriteToFile(plistPath);

				//Remove swift files added in IncludeInXcodeProject
				string projPath = ActualUnityEditor.iOS.Xcode.PBXProject.GetPBXProjectPath(path);
				var proj = new ActualUnityEditor.iOS.Xcode.PBXProject();
				proj.ReadFromFile(projPath);

				string unityFrameworkTargetGuid = proj.GetUnityFrameworkTargetGuid();

				// Folder containing Swift files you want to remove
				string swiftFolder = Path.Combine(path, "Libraries", "Skillz", "Internal", "Build", "iOS", "IncludeInXcode", "SkillzLiveActivity");
				UnityEngine.Debug.Log($"🧹 Removed {swiftFolder} from UnityFramework target");
				if (Directory.Exists(swiftFolder))
				{
					foreach (var file in Directory.GetFiles(swiftFolder, "*.swift", SearchOption.AllDirectories))
					{
						string relativePath = file.Replace(path + "/", "");

						string guid = proj.FindFileGuidByProjectPath(relativePath);
						if (!string.IsNullOrEmpty(guid))
						{
							proj.RemoveFileFromBuild(unityFrameworkTargetGuid, guid);
							proj.RemoveFile(guid);
							UnityEngine.Debug.Log($"🧹 Removed {relativePath} from UnityFramework target");
						}
					}
				}

				proj.WriteToFile(projPath);
			}
		}
		private static void IntegrateRichPushMedia(ActualUnityEditor.BuildTarget build, string path)
		{
			if (build == ActualUnityEditor.BuildTarget.iOS)
			{
				//Modifying project to add Rich Push Notification Extensions

				string projectFilePath = Path.Combine(path, "Unity-iPhone.xcodeproj");
				string builtProductsDir = Path.Combine(Application.dataPath, "Skillz", "Internal", "Build", "iOS", "IncludeInXcode", "SkillzRichPush");
				string mainAppTargetName = "Unity-iPhone"; // typically the Unity default
				string bundleId = ActualUnityEditor.PlayerSettings.GetApplicationIdentifier(ActualUnityEditor.BuildTargetGroup.iOS);

				// Define the two Ruby scripts to execute
				string[] rubyScripts = {
					"add_notification_service_extension_target.rb",
					"add_notification_content_extension_target.rb"
				};

				// Execute each Ruby script with the same configuration
				foreach (string scriptName in rubyScripts)
				{
					string frameworkScriptPath = Path.Combine(Application.dataPath, "Skillz", "Internal", "Build", "iOS", "IncludeInXcode", "SkillzRichPush", scriptName);

					if (!File.Exists(frameworkScriptPath))
					{
						Debug.LogError($"Skillz Rich Push Notification script not found: {scriptName}");
						continue;
					}

					Debug.Log($"[RichPush] Executing {scriptName}...");

					var process = new System.Diagnostics.Process
					{
						StartInfo = new System.Diagnostics.ProcessStartInfo
						{
							FileName = "/usr/bin/ruby",
							Arguments = $"\"{frameworkScriptPath}\"",
							UseShellExecute = false,
							RedirectStandardOutput = true,
							RedirectStandardError = true
						}
					};

					// Set required environment variables for the Ruby script
					process.StartInfo.EnvironmentVariables["PROJECT_FILE_PATH"] = projectFilePath;
					process.StartInfo.EnvironmentVariables["BUILT_PRODUCTS_DIR"] = builtProductsDir;
					process.StartInfo.EnvironmentVariables["TARGET_NAME"] = mainAppTargetName;
					process.StartInfo.EnvironmentVariables["PROJECT_FOLDER_PATH"] = path;
					process.StartInfo.EnvironmentVariables["BUNDLE_ID"] = bundleId;
					process.StartInfo.EnvironmentVariables["PROVISIONING_PROFILE_SPECIFIER"] = ActualUnityEditor.PlayerSettings.iOS.iOSManualProvisioningProfileID;

					try
					{
						process.Start();
						string output = process.StandardOutput.ReadToEnd();
						string error = process.StandardError.ReadToEnd();
						process.WaitForExit();

						Debug.Log($"[RichPush] {scriptName} output:\n{output}");
						if (!string.IsNullOrEmpty(error))
						{
							Debug.LogError($"[RichPush] {scriptName} stderr:\n{error}");
						}

						if (process.ExitCode != 0)
						{
							Debug.LogWarning($"[RichPush] {scriptName} failed with exit code {process.ExitCode}");
						}
					}
					catch (System.Exception ex)
					{
						Debug.LogError($"[RichPush] Failed to execute {scriptName}: {ex.Message}");
					}
				}

				//Remove swift files added in IncludeInXcodeProject
				string projPath = ActualUnityEditor.iOS.Xcode.PBXProject.GetPBXProjectPath(path);
				var proj = new ActualUnityEditor.iOS.Xcode.PBXProject();
				proj.ReadFromFile(projPath);

            string[] originalFrameworkPaths = {
                "Frameworks/Skillz/Internal/Build/iOS/IncludeInXcode/SkillzRichPush/SkillzNotificationContent/CTNotificationContent.xcframework",
                "Frameworks/Skillz/Internal/Build/iOS/IncludeInXcode/SkillzRichPush/SkillzNotificationService/CleverTapSDK.xcframework",
                "Frameworks/Skillz/Internal/Build/iOS/IncludeInXcode/SkillzRichPush/SkillzNotificationService/SDWebImage.xcframework"
            };

            //Remove swift files added in IncludeInXcodeProject
            string unityFrameworkTargetGuid2 = proj.GetUnityFrameworkTargetGuid();

            foreach (string frameworkPath in originalFrameworkPaths)
            {
                string guid = proj.FindFileGuidByProjectPath(frameworkPath);
                if (!string.IsNullOrEmpty(guid))
                {
                    Debug.Log($"🗑️ Removing original framework reference: {frameworkPath}");

                    // Remove from all targets
                    string mainTargetGuid = proj.GetUnityMainTargetGuid();
                    string unityFrameworkTargetGuid = proj.GetUnityFrameworkTargetGuid();

                    proj.RemoveFileFromBuild(mainTargetGuid, guid);
                    proj.RemoveFileFromBuild(unityFrameworkTargetGuid2, guid);
                    proj.RemoveFile(guid);
                    proj.WriteToFile(projPath);

                    Debug.Log($"✅ Removed original framework: {frameworkPath}");
                }
            }

				// Clean up Swift files from both extension directories
				string[] swiftFolders = {
					Path.Combine(path, "Libraries", "Skillz", "Internal", "Build", "iOS", "IncludeInXcode", "SkillzRichPush"),
					Path.Combine(path, "Libraries", "Skillz", "Internal", "Build", "iOS", "IncludeInXcode", "SkillzNotificationService"),
					Path.Combine(path, "Libraries", "Skillz", "Internal", "Build", "iOS", "IncludeInXcode", "SkillzNotificationContent")
				};

				foreach (string swiftFolder in swiftFolders)
				{
					UnityEngine.Debug.Log($"🧹 Cleaning up {swiftFolder} from UnityFramework target");
					if (Directory.Exists(swiftFolder))
					{
						foreach (var file in Directory.GetFiles(swiftFolder, "*", SearchOption.AllDirectories))
						{
							string relativePath = file.Replace(path + "/", "");

							string guid = proj.FindFileGuidByProjectPath(relativePath);
							if (!string.IsNullOrEmpty(guid))
							{
								proj.RemoveFileFromBuild(unityFrameworkTargetGuid2, guid);
								proj.RemoveFile(guid);
								UnityEngine.Debug.Log($"🧹 Removed {relativePath} from UnityFramework target");
							}
						}
					}
				}

				proj.WriteToFile(projPath);
			}
		}

		private static void IntegrateAppLovinQualityService(ActualUnityEditor.BuildTarget build, string path)
		{
			if (build == ActualUnityEditor.BuildTarget.iOS)
			{
				Debug.Log("[AppLovinQualityService] Starting AppLovin Quality Service integration...");

				// Find the AppLovin setup script in the Unity SDK package
				string sourceScriptPath = Path.Combine(Application.dataPath, "Skillz", "Internal", "Build", "iOS", "IncludeInXcode", "AppLovinQualityService", "AppLovinQualityServiceSetup-ios.rb");

				if (!File.Exists(sourceScriptPath))
				{
					Debug.LogWarning("[AppLovinQualityService] Setup script not found. AppLovin Quality Service will not be integrated. Expected at: " + sourceScriptPath);
					return;
				}

				// The script needs to be in the Xcode project root directory (where the .xcodeproj file is)
				string projectRoot = path;
				string setupScriptPath = Path.Combine(projectRoot, "AppLovinQualityServiceSetup-ios.rb");

				// Copy the script to the Xcode project root
				try
				{
					File.Copy(sourceScriptPath, setupScriptPath, true);
					Debug.Log($"[AppLovinQualityService] Copied setup script to Xcode project root: {setupScriptPath}");
				}
				catch (System.Exception ex)
				{
					Debug.LogError($"[AppLovinQualityService] Failed to copy setup script: {ex.Message}");
					return;
				}

				string projectFilePath = Path.Combine(path, "Unity-iPhone.xcodeproj");
				string mainAppTargetName = "Unity-iPhone";

				Debug.Log($"[AppLovinQualityService] Target: {mainAppTargetName}");

				var process = new System.Diagnostics.Process
				{
					StartInfo = new System.Diagnostics.ProcessStartInfo
					{
						FileName = "/usr/bin/ruby",
						Arguments = $"\"{setupScriptPath}\" install -targetname \"{mainAppTargetName}\" -localframeworks \"Skillz\"",
						UseShellExecute = false,
						RedirectStandardOutput = true,
						RedirectStandardError = true,
						WorkingDirectory = projectRoot
					}
				};

				// Set required environment variables for the Ruby script
				process.StartInfo.EnvironmentVariables["PROJECT_FILE_PATH"] = projectFilePath;
				process.StartInfo.EnvironmentVariables["TARGET_NAME"] = mainAppTargetName;
				process.StartInfo.EnvironmentVariables["PROJECT_FOLDER_PATH"] = path;

				try
				{
					process.Start();
					string output = process.StandardOutput.ReadToEnd();
					string error = process.StandardError.ReadToEnd();
					process.WaitForExit();

					Debug.Log($"[AppLovinQualityService] Setup script output:\n{output}");
					if (!string.IsNullOrEmpty(error))
					{
						Debug.LogWarning($"[AppLovinQualityService] Setup script stderr:\n{error}");
					}

					if (process.ExitCode == 0)
					{
						Debug.Log("[AppLovinQualityService] Successfully integrated AppLovin Quality Service");
					}
					else
					{
						Debug.LogWarning($"[AppLovinQualityService] Setup script exited with code {process.ExitCode}. AppLovin Quality Service may not be fully integrated.");
					}
				}
				catch (System.Exception ex)
				{
					Debug.LogError($"[AppLovinQualityService] Failed to execute setup script: {ex.Message}");
				}
			}
		}

		private static void SetAllowSkillzExit(string skillzPlusUnityPath)
		{
			Debug.Log($"[Skillz] Setting allowExit at '{skillzPlusUnityPath}'");

			var allLines = File.ReadAllLines(skillzPlusUnityPath).ToList();
			var index = allLines.FindIndex(0, line => line.Contains("allowExit:YES"));
			if (index == -1)
			{
				Debug.LogWarning($"[Skillz] Could not find 'allowExit:YES'!");
				return;
			}

			var allowExit = SkillzSettings.Instance.AllowSkillzExit ? "YES" : "NO";
			allLines[index] = allLines[index].Replace("allowExit:YES", $"allowExit:{allowExit}");

			File.WriteAllLines(skillzPlusUnityPath, allLines);
		}

		private static void SetGameHasSyncBot(string skillzPlusUnityPath)
		{
			Debug.Log($"[Skillz] Setting game has sync bot at '{skillzPlusUnityPath}'");

			var allLines = File.ReadAllLines(skillzPlusUnityPath).ToList();
			var index = allLines.FindIndex(0, line => line.Contains("setGameHasSyncBot:NO"));
			if (index == -1)
			{
				Debug.LogWarning($"[Skillz] Could not find 'setGameHasSyncBot:NO'!");
				return;
			}

			var allowExit = SkillzSettings.Instance.HasSyncBot ? "YES" : "NO";
			allLines[index] = allLines[index].Replace("setGameHasSyncBot:NO", $"setGameHasSyncBot:{allowExit}");

			File.WriteAllLines(skillzPlusUnityPath, allLines);
		}

		private static bool SetUpSDKFiles(string projPath)
		{
			//Ask the user for the embeddedframework path if necessary.
			bool askForPath = true;
			string sdkPath = ".dummy";
			if (AutoBuild_On)
			{
				if (new DirectoryInfo(AutoBuild_SkillzPath).Exists)
				{
					askForPath = false;
					sdkPath = AutoBuild_SkillzPath;
				}
				else
				{
					ActualUnityEditor.EditorUtility.DisplayDialog("Skillz auto-build failed!",
					                            "Couldn't find the directory '" + AutoBuild_SkillzPath +
					                            	"'; please locate it manually in the following dialog.",
					                            "OK");
				}
			}

			var specialSdkPath = Path.Combine(Application.dataPath, "Plugins", "iOS", "Skillz.framework");
			if (System.IO.Directory.Exists(specialSdkPath))
			{
				// The iOS SDK was found at the 'special' path, so skip
				// prompting the user for its location.
				Debug.Log($"Adding Skillz.framework found at '{specialSdkPath}'");
				sdkPath = specialSdkPath;
			}
			else
			{
				while (askForPath && Path.GetFileName(sdkPath) != "Skillz.framework")
				{
					//If the user hit "cancel" on the dialog, quit out.
					if (sdkPath == "")
					{
						UnityEngine.Debug.Log("You canceled the auto-copying of the 'Skillz.framework'. " +
											"You must copy it yourself into '" + projPath + "' before building the XCode project.");
						return true;
					}

					sdkPath = ActualUnityEditor.EditorUtility.OpenFolderPanel("Select the Skillz.framework file",
															"", "");
				}
			}

			//Copy the SDK files into the XCode project.
			try
			{
				DirectoryInfo newDir = new DirectoryInfo(Path.Combine(projPath, "Skillz.framework"));
				if (newDir.Exists)
				{
					newDir.Delete();
					newDir.Create();
				}
				if (!CopyFolder(new DirectoryInfo(sdkPath), newDir))
				{
					newDir.Delete();
					throw new IOException("Couldn't copy the .framework contents");
				}
			}
			catch (System.Exception e)
			{
				PrintSDKFileError(e, sdkPath, projPath);
				return false;
			}

			return true;
		}
		private static bool CopyFolder(DirectoryInfo oldPath, DirectoryInfo newPath)
		{
			if (!oldPath.Exists)
			{
				return false;
			}
			if (!newPath.Exists)
			{
				newPath.Create();
			}

			//Copy each file.
			foreach (FileInfo oldFile in oldPath.GetFiles())
			{
				oldFile.CopyTo(Path.Combine(newPath.FullName, oldFile.Name), true);
			}
			//Copy each subdirectory.
			foreach (DirectoryInfo oldSubDir in oldPath.GetDirectories())
			{
				DirectoryInfo newSubDir = newPath.CreateSubdirectory(oldSubDir.Name);
				if (!CopyFolder(oldSubDir, newSubDir))
				{
					return false;
				}
			}

			return true;
		}
		private static void PrintSDKFileError(System.Exception e, string sdkPath, string projPath)
		{
			string manualInstructions = "Failed to copy the Skillz SDK files. Please manually copy '" + sdkPath +
										"' to '" + projPath + "/'. If this error persists, please contact " +
										"integrations@skillz.com.\n\nError: " + e.Message;
			ActualUnityEditor.EditorUtility.DisplayDialog("Skillz SDK setup failed!", manualInstructions, "OK");
		}
		private static void AddTimestamp(string parentFolderPath)
		{
			// Load the target file
			string filePath = parentFolderPath + "/MainApp/main.mm";
			string contents = File.ReadAllText(filePath);
			
			// Add timestamp to NSLog
			System.DateTime now = System.DateTime.Now;
			contents = contents.Replace("return 0;", "NSLog(@\"Build Time = " + now.ToString() + "\");\n\t\treturn 0;");

			// Replace existing file with new version
			File.Delete(filePath);
			File.WriteAllText(filePath, contents);
		}

		private static void AddOrientationValueToSkillzFrameworkInfoPlist(string buildPath)
        {
            string orientationValue = SkillzSettings.Instance.Orientation.ToString().ToLowerInvariant();

            // Try multiple possible locations for the Skillz framework
            string[] possiblePaths = {
                Path.Combine(buildPath, "Pods", "Skillz", "Skillz.framework", "Info.plist"),
                Path.Combine(buildPath, "Pods", "Development Pods", "Skillz", "Skillz.framework", "Info.plist"),
            };

            foreach (string plistPath in possiblePaths)
            {
                if (File.Exists(plistPath))
                {
                    try
                    {
                        // Check if plist is binary
                        bool isBinary = IsBinaryPlist(plistPath);
                        string tempXmlPath = plistPath + ".xml";

                        if (isBinary)
                        {
                            // Convert binary to XML using plutil
                            var convertProcess = new System.Diagnostics.Process
                            {
                                StartInfo = new System.Diagnostics.ProcessStartInfo
                                {
                                    FileName = "/usr/bin/plutil",
                                    Arguments = $"-convert xml1 \"{plistPath}\" -o \"{tempXmlPath}\"",
                                    UseShellExecute = false,
                                    RedirectStandardOutput = true,
                                    RedirectStandardError = true,
                                    CreateNoWindow = true
                                }
                            };
                            convertProcess.Start();
                            convertProcess.WaitForExit();

                            if (convertProcess.ExitCode != 0 || !File.Exists(tempXmlPath))
                            {
                                continue;
                            }
                        }
                        else
                        {
                            File.Copy(plistPath, tempXmlPath, true);
                        }

                        // Read and modify the XML plist
                        PlistDocument plist = new PlistDocument();
                        plist.ReadFromFile(tempXmlPath);
                        var root = plist.root;

                        PlistElementDict skillzDict;
                        if (root.values.ContainsKey("skillz"))
                        {
                            skillzDict = root["skillz"].AsDict();
                        }
                        else
                        {
                            skillzDict = root.CreateDict("skillz");
                        }

                        skillzDict.SetString("orientation", orientationValue);
                        plist.WriteToFile(tempXmlPath);

                        // Convert back to original format
                        if (isBinary)
                        {
                            var convertBackProcess = new System.Diagnostics.Process
                            {
                                StartInfo = new System.Diagnostics.ProcessStartInfo
                                {
                                    FileName = "/usr/bin/plutil",
                                    Arguments = $"-convert binary1 \"{tempXmlPath}\" -o \"{plistPath}\"",
                                    UseShellExecute = false,
                                    RedirectStandardOutput = true,
                                    RedirectStandardError = true,
                                    CreateNoWindow = true
                                }
                            };
                            convertBackProcess.Start();
                            convertBackProcess.WaitForExit();
                        }
                        else
                        {
                            File.Copy(tempXmlPath, plistPath, true);
                        }

                        // Clean up temp file
                        if (File.Exists(tempXmlPath))
                        {
                            File.Delete(tempXmlPath);
                        }

                        return;
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogWarning($"[SkillzPostProcess] Failed to modify Skillz framework Info.plist at {plistPath}: {e.Message}");
                    }
                }
            }
        }

        private static bool IsBinaryPlist(string plistPath)
        {
            try
            {
                using (var fileStream = new FileStream(plistPath, FileMode.Open, FileAccess.Read))
                {
                    byte[] header = new byte[6];
                    int bytesRead = fileStream.Read(header, 0, 6);
                    if (bytesRead < 6)
                        return false;

                    string headerString = System.Text.Encoding.ASCII.GetString(header);
                    return headerString == "bplist";
                }
            }
            catch
            {
                return false;
            }
        }
	}

//Restore the warnings that were disabled.
#pragma warning restore 162, 429
}
#endif
