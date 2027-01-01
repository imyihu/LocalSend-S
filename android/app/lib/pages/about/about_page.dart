import 'package:flutter/material.dart';
import 'package:localsend_app/gen/strings.g.dart';
import 'package:localsend_app/widget/local_send_logo.dart';
import 'package:localsend_app/widget/responsive_list_view.dart';

class AboutPage extends StatelessWidget {
  const AboutPage();

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: Text(t.aboutPage.title),
      ),
      body: const ResponsiveListView(
        padding: EdgeInsets.symmetric(horizontal: 15),
        children: [
          SizedBox(height: 28),
          LocalSendLogo(withText: true),
          SizedBox(height: 18),
          Padding(
            padding: EdgeInsets.symmetric(horizontal: 12),
            child: Text(
              '基于 LocalSend 衍生的兼容原版的美化界面 + 优化操作，感谢原作者！',
              textAlign: TextAlign.center,
              style: TextStyle(height: 1.6),
            ),
          ),
          SizedBox(height: 28),
        ],
      ),
    );
  }
}
