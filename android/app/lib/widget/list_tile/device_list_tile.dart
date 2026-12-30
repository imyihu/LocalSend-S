import 'package:flutter/material.dart';
import 'package:localsend_app/util/device_type_ext.dart';
import 'package:localsend_app/widget/custom_progress_bar.dart';
import 'package:localsend_app/widget/simple/simple_ui.dart';
import 'package:localsend_isolates/model/device.dart';

/// Device card in the style of the desktop "简约版": outline icon on top,
/// bold alias, then a gray "type · ip" line.
class DeviceListTile extends StatelessWidget {
  final Device device;
  final bool isFavorite;

  /// If not null, this name is used instead of [Device.alias].
  /// This is the case when the device is marked as favorite.
  final String? nameOverride;

  final String? info;
  final double? progress;
  final VoidCallback? onTap;
  final VoidCallback? onDetailsTap;

  const DeviceListTile({
    required this.device,
    this.isFavorite = false,
    this.nameOverride,
    this.info,
    this.progress,
    this.onTap,
    this.onDetailsTap,
  });

  @override
  Widget build(BuildContext context) {
    final typeLabel = switch (device.deviceType) {
      DeviceType.mobile => '手机',
      DeviceType.desktop => '电脑',
      DeviceType.web => '网页',
      DeviceType.headless => '设备',
      DeviceType.server => '服务器',
    };
    final address = device.ip ?? 'WebRTC';

    return SimpleCard(
      onTap: onTap,
      padding: const EdgeInsets.fromLTRB(14, 12, 14, 14),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        mainAxisSize: MainAxisSize.min,
        children: [
          Row(
            children: [
              Icon(device.deviceType.outlineIcon, size: 22, color: SimpleColors.primary),
              const Spacer(),
              if (isFavorite) const Icon(Icons.check_circle, size: 15, color: SimpleColors.primary),
              if (onDetailsTap != null)
                InkWell(
                  onTap: onDetailsTap,
                  borderRadius: BorderRadius.circular(20),
                  child: const Padding(
                    padding: EdgeInsets.only(left: 6),
                    child: Icon(Icons.more_horiz, size: 18, color: Color(0xFFB9B9BE)),
                  ),
                ),
            ],
          ),
          const SizedBox(height: 14),
          Text(
            nameOverride ?? device.alias,
            style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w600, color: SimpleColors.text),
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
          ),
          const SizedBox(height: 4),
          if (info != null)
            Text(info!, style: SimpleText.rowDesc, maxLines: 2, overflow: TextOverflow.ellipsis)
          else if (progress != null)
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 4),
              child: CustomProgressBar(progress: progress!),
            )
          else
            Text(
              '$typeLabel · $address',
              style: SimpleText.rowDesc,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
            ),
        ],
      ),
    );
  }
}
