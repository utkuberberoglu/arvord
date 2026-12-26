# Applies a company to the iPhone project - run by release/build-mobile.sh in its TEMPORARY copy of Mobile/, never on
# the product's own files. It sets the bundle ids and the Apple team, writes the entitlements (pushes, the keychain
# group the app shares with its notification extension) and adds the notification service extension target
# (ios/NotificationService) once. Needs the xcodeproj gem, which CocoaPods brings.
#
#   ruby ios/tools/configure_company.rb assets/company.json release|debug
require 'json'
require 'xcodeproj'

company = JSON.parse(File.read(ARGV[0]))
mode = ARGV[1] || 'release'
bundle = company.fetch('iosBundleId')
team = company.fetch('appleTeamId')
abort 'company.json needs iosBundleId and appleTeamId for an iPhone build.' if bundle.to_s.empty? || team.to_s.empty?
group = "#{team}.#{bundle}.shared"

def plist(values)
  body = values.map do |key, value|
    item = value.is_a?(Array) ? "<array>#{value.map { |v| "<string>#{v}</string>" }.join}</array>" : "<string>#{value}</string>"
    "\t<key>#{key}</key>\n\t#{item}"
  end.join("\n")
  %(<?xml version="1.0" encoding="UTF-8"?>\n<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">\n<plist version="1.0">\n<dict>\n#{body}\n</dict>\n</plist>\n)
end

File.write('ios/Runner/Runner.entitlements', plist(
  'aps-environment' => mode == 'debug' ? 'development' : 'production',
  'keychain-access-groups' => ["$(AppIdentifierPrefix)#{bundle}.shared"]
))
File.write('ios/NotificationService/NotificationService.entitlements', plist(
  'keychain-access-groups' => ["$(AppIdentifierPrefix)#{bundle}.shared"]
))
File.write('ios/Flutter/Company.xcconfig', <<~XCCONFIG)
  // Written by release/build-mobile.sh for #{company['name']}.
  BPM_APP_NAME = #{company['name']}
  BPM_KEYCHAIN_GROUP = #{group}
XCCONFIG

project = Xcodeproj::Project.open('ios/Runner.xcodeproj')
runner = project.targets.find { |t| t.name == 'Runner' }
runner.build_configurations.each do |config|
  config.build_settings['PRODUCT_BUNDLE_IDENTIFIER'] = bundle
  config.build_settings['DEVELOPMENT_TEAM'] = team
  config.build_settings['CODE_SIGN_ENTITLEMENTS'] = 'Runner/Runner.entitlements'
  config.build_settings['CODE_SIGN_STYLE'] = 'Automatic'
end

extension = project.targets.find { |t| t.name == 'NotificationService' }
unless extension
  extension = project.new_target(:app_extension, 'NotificationService', :ios, '13.0')
  folder = project.main_group.find_subpath('NotificationService', true)
  folder.set_source_tree('<group>')
  folder.set_path('NotificationService')
  extension.add_file_references([folder.new_reference('NotificationService.swift')])
  folder.new_reference('Info.plist')
  folder.new_reference('NotificationService.entitlements')
  embed = runner.new_copy_files_build_phase('Embed Foundation Extensions')
  embed.dst_subfolder_spec = '13' # PlugIns
  embed.add_file_reference(extension.product_reference).settings = { 'ATTRIBUTES' => ['RemoveHeadersOnCopy'] }
  runner.add_dependency(extension)
end
# The extension is embedded before Flutter's "Thin Binary" script: after it, Xcode finds a cycle in Runner.
embed = runner.copy_files_build_phases.find { |p| p.name == 'Embed Foundation Extensions' }
thin = runner.shell_script_build_phases.find { |p| p.name == 'Thin Binary' }
if embed && thin && runner.build_phases.index(embed) > runner.build_phases.index(thin)
  runner.build_phases.delete(embed)
  runner.build_phases.insert(runner.build_phases.index(thin), embed)
end
extension.build_configurations.each do |config|
  # The app's own xcconfig: the same version numbers (Apple wants them equal) and the company's values.
  runner_config = runner.build_configurations.find { |c| c.name == config.name }
  config.base_configuration_reference = runner_config&.base_configuration_reference
  settings = config.build_settings
  # Said here, not left to the gem: newer xcodeproj versions leave it out, and an empty name makes ".appex" twice.
  settings['PRODUCT_NAME'] = '$(TARGET_NAME)'
  settings['PRODUCT_BUNDLE_IDENTIFIER'] = "#{bundle}.NotificationService"
  settings['DEVELOPMENT_TEAM'] = team
  settings['CODE_SIGN_STYLE'] = 'Automatic'
  settings['INFOPLIST_FILE'] = 'NotificationService/Info.plist'
  settings['CODE_SIGN_ENTITLEMENTS'] = 'NotificationService/NotificationService.entitlements'
  settings['SWIFT_VERSION'] = '5.0'
  settings['IPHONEOS_DEPLOYMENT_TARGET'] = '13.0'
  settings['TARGETED_DEVICE_FAMILY'] = '1,2'
  settings['SKIP_INSTALL'] = 'YES'
end
project.save
puts "iPhone project set for #{company['name']} (#{bundle})."
