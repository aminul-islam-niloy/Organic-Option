using OrganicOption.Domain.Entities;
using OrganicOption.Domain.Enums;

namespace OrganicOption.Infrastructure.Persistence;

/// <summary>
/// BR-75 starting content: legal / information pages and help-centre questions per app (en + bn, markdown).
/// Admins edit them afterwards (AdminContent); the texts are a starting point the owner has reviewed legally.
/// </summary>
internal static partial class SeedData
{
    public static IEnumerable<ContentPage> ContentPages()
    {
        var pages = new (string Slug, BlogAudience Audience, int Sort, string TitleEn, string TitleBn, string BodyEn, string BodyBn)[]
        {
            ("terms", BlogAudience.Customer, 1, "Terms and conditions", "শর্তাবলি", CustomerTermsEn, CustomerTermsBn),
            ("terms", BlogAudience.Farmer, 1, "Terms for farmers", "কৃষকদের জন্য শর্তাবলি", FarmerTermsEn, FarmerTermsBn),
            ("terms", BlogAudience.Rider, 1, "Terms for riders", "রাইডারদের জন্য শর্তাবলি", RiderTermsEn, RiderTermsBn),
            ("privacy", BlogAudience.All, 2, "Privacy policy", "গোপনীয়তা নীতি", PrivacyEn, PrivacyBn),
            ("refund-policy", BlogAudience.Customer, 3, "Returns and refunds", "ফেরত ও রিফান্ড নীতি", RefundEn, RefundBn),
            ("about", BlogAudience.All, 4, "About Organic Option", "অর্গানিক অপশন সম্পর্কে", AboutEn, AboutBn),
            ("delivery-policy", BlogAudience.Customer, 5, "Delivery policy", "ডেলিভারি নীতি", DeliveryEn, DeliveryBn)
        };
        return pages.Select((p, i) => new ContentPage
        {
            Id = Id(20, i + 1),
            Slug = p.Slug,
            Audience = p.Audience,
            SortOrder = p.Sort,
            TitleEn = p.TitleEn,
            TitleBn = p.TitleBn,
            BodyEn = p.BodyEn,
            BodyBn = p.BodyBn,
            IsPublished = true,
            CreatedBy = "SYSTEM",
            CreatedDateTime = SeedTime
        });
    }

    public static IEnumerable<FaqItem> FaqItems()
    {
        const BlogAudience c = BlogAudience.Customer, f = BlogAudience.Farmer, r = BlogAudience.Rider, all = BlogAudience.All;
        var items = new (BlogAudience Audience, FaqTopic Topic, string QEn, string QBn, string AEn, string ABn)[]
        {
            // customers
            (c, FaqTopic.Orders, "Do I need an account to shop?", "কেনাকাটার জন্য কি অ্যাকাউন্ট লাগবে?",
                "No. You can browse and fill your cart as a guest. You log in only to place the order, and your cart moves into your account.",
                "না। অ্যাকাউন্ট ছাড়াই পণ্য দেখতে ও কার্টে রাখতে পারেন। শুধু অর্ডার দেওয়ার সময় লগইন করতে হয়, তখন কার্টটি আপনার অ্যাকাউন্টে চলে আসে।"),
            (c, FaqTopic.Orders, "Why was my order cancelled?", "আমার অর্ডার কেন বাতিল হলো?",
                "Each shop has a few minutes to confirm a new order. If it does not answer, or the goods are not available, the order is cancelled and you are not charged. The notification tells you the reason.",
                "প্রতিটি দোকান নতুন অর্ডার নিশ্চিত করার জন্য কয়েক মিনিট সময় পায়। দোকান সাড়া না দিলে বা পণ্য না থাকলে অর্ডার বাতিল হয় এবং কোনো টাকা কাটা হয় না। নোটিফিকেশনে কারণ জানানো হয়।"),
            (c, FaqTopic.Delivery, "How is the delivery charge calculated?", "ডেলিভারি চার্জ কীভাবে হিসাব হয়?",
                "One charge for each delivery, by the distance from the shop to your address and the size of the goods. Shops close to each other go in one delivery, with only a small amount for each further shop. Shops far from each other come in separate deliveries. Checkout shows the exact charge before you confirm.",
                "প্রতি ডেলিভারিতে একটি চার্জ: দোকান থেকে আপনার ঠিকানার দূরত্ব ও পণ্যের পরিমাণ অনুযায়ী। কাছাকাছি দোকানের পণ্য এক ডেলিভারিতে আসে, তখন প্রতিটি বাড়তি দোকানের জন্য শুধু অল্প টাকা যোগ হয়। দূরের দোকানের পণ্য আলাদা ডেলিভারিতে আসে। নিশ্চিত করার আগেই চেকআউটে সঠিক চার্জ দেখানো হয়।"),
            (c, FaqTopic.Delivery, "What is the delivery code?", "ডেলিভারি কোড কী?",
                "A short code in your order. Give it to the rider only after you have your goods in hand — it confirms the delivery.",
                "আপনার অর্ডারে দেখানো একটি ছোট কোড। পণ্য হাতে পাওয়ার পরই কোডটি রাইডারকে দিন — এতে ডেলিভারি নিশ্চিত হয়।"),
            (c, FaqTopic.Payments, "Which payment methods can I use?", "কোন কোন পদ্ধতিতে পেমেন্ট করা যায়?",
                "Cash on delivery, card and bKash; the checkout shows what is possible for your order. With bKash you send the amount to our number and write the transaction ID (TrxID) in the app. We check it and confirm your order.",
                "ক্যাশ অন ডেলিভারি, কার্ড ও বিকাশ; আপনার অর্ডারে কোনগুলো চলবে তা চেকআউটে দেখা যায়। বিকাশে আমাদের নম্বরে টাকা পাঠিয়ে অ্যাপে ট্রানজেকশন আইডি (TrxID) লিখুন। আমরা যাচাই করে অর্ডার নিশ্চিত করি।"),
            (c, FaqTopic.Returns, "Something was spoiled or missing. What do I do?", "পণ্য নষ্ট বা কম এসেছে। কী করব?",
                "Open the order within 24 hours of delivery and tap **Report a problem**. Choose the items and the reason and add photos. You see the decision in the app.",
                "ডেলিভারির ২৪ ঘণ্টার মধ্যে অর্ডারটি খুলে **সমস্যা জানান** চাপুন। পণ্য ও কারণ বেছে নিয়ে ছবি যোগ করুন। সিদ্ধান্ত অ্যাপেই দেখতে পাবেন।"),
            (c, FaqTopic.Account, "How do I change my address or language?", "ঠিকানা বা ভাষা কীভাবে বদলাব?",
                "Go to **Account**: add or edit addresses with a map pin, and switch the language there or in the top bar menu.",
                "**অ্যাকাউন্ট**-এ যান: সেখানে ম্যাপ পিনসহ ঠিকানা যোগ বা সম্পাদনা করুন এবং সেখানে বা উপরের মেনু থেকে ভাষা বদলান।"),
            // farmers
            (f, FaqTopic.Shop, "How do I open my shop?", "কীভাবে দোকান খুলব?",
                "Fill in your farmer profile with your NID, then your shop details with the map pin. Our team checks them and your shop goes live — you can add products meanwhile.",
                "প্রথমে এনআইডিসহ কৃষক প্রোফাইল, তারপর ম্যাপ পিনসহ দোকানের তথ্য দিন। আমাদের টিম যাচাই করলে দোকান চালু হয় — এর মধ্যে পণ্য যোগ করে রাখতে পারেন।"),
            (f, FaqTopic.Shop, "Why was my product blocked?", "আমার পণ্য কেন ব্লক হলো?",
                "Our team blocks listings that break the rules, for example illegal or restricted goods or misleading photos. The reason is shown on the product. Contact us if you think it is a mistake.",
                "নিয়ম ভাঙলে, যেমন অবৈধ বা নিষিদ্ধ পণ্য কিংবা বিভ্রান্তিকর ছবি থাকলে, আমাদের টিম পণ্যটি ব্লক করে। কারণটি পণ্যের সাথে দেখানো হয়। ভুল মনে হলে আমাদের সাথে যোগাযোগ করুন।"),
            (f, FaqTopic.Orders, "What if I don't accept an order in time?", "সময়মতো অর্ডার গ্রহণ না করলে কী হয়?",
                "Orders not accepted in time are cancelled automatically. Keep notifications on while your shop is open, or switch the shop to closed.",
                "সময়মতো গ্রহণ না করা অর্ডার নিজে থেকেই বাতিল হয়ে যায়। দোকান খোলা থাকলে নোটিফিকেশন চালু রাখুন, না হলে দোকান বন্ধ করে দিন।"),
            (f, FaqTopic.Shop, "How do I set a fair price?", "ন্যায্য দাম কীভাবে ঠিক করব?",
                "When you add or edit a product, the price guide shows today's market rate and what similar shops nearby charge.",
                "পণ্য যোগ বা সম্পাদনার সময় দামের গাইডে আজকের বাজারদর এবং কাছের একই রকম দোকানের দাম দেখানো হয়।"),
            (f, FaqTopic.Wallet, "When do I get paid?", "টাকা কখন পাব?",
                "Your earning for an order reaches your wallet once the order is delivered. Request a withdrawal to bKash, Nagad, Rocket or a bank account from **Wallet**.",
                "অর্ডার ডেলিভারি হলেই আপনার আয় ওয়ালেটে জমা হয়। **ওয়ালেট** থেকে বিকাশ, নগদ, রকেট বা ব্যাংক অ্যাকাউন্টে টাকা তোলার অনুরোধ করুন।"),
            (f, FaqTopic.Safety, "What can I write in the shop notice?", "দোকানের নোটিশে কী লিখতে পারি?",
                "Anything customers should know before ordering — delivery days, minimum quantities, how you pack. Keep it short and polite, and no phone numbers for sales outside the app.",
                "অর্ডারের আগে ক্রেতার যা জানা দরকার — ডেলিভারির দিন, সর্বনিম্ন পরিমাণ, প্যাকিংয়ের ধরন। ছোট ও ভদ্রভাবে লিখুন; অ্যাপের বাইরে বিক্রির জন্য ফোন নম্বর দেবেন না।"),
            // riders
            (r, FaqTopic.Delivery, "How do I get orders?", "কীভাবে অর্ডার পাব?",
                "Start a shift with your vehicle, bag and cold box. While you are online we offer you orders near you; each offer waits only a short time.",
                "যানবাহন, ব্যাগ ও কোল্ড বক্সের তথ্য দিয়ে শিফট শুরু করুন। অনলাইন থাকলে কাছের অর্ডার অফার করা হয়; প্রতিটি অফার অল্প সময় থাকে।"),
            (r, FaqTopic.Delivery, "The customer is not answering. What now?", "ক্রেতা ফোন ধরছেন না। এখন কী করব?",
                "Call from the delivery screen and wait a few minutes at the address. If you still cannot deliver, report a failed delivery with the reason; our team decides what happens next.",
                "ডেলিভারি স্ক্রিন থেকে ফোন করুন এবং ঠিকানায় কয়েক মিনিট অপেক্ষা করুন। তবুও ডেলিভারি না হলে কারণসহ ব্যর্থ ডেলিভারি জানান; পরবর্তী সিদ্ধান্ত আমাদের টিম নেবে।"),
            (r, FaqTopic.Wallet, "Why don't I get new offers?", "নতুন অফার পাচ্ছি না কেন?",
                "You may have reached your cash-in-hand limit. Deposit the cash you collected from **Wallet**; offers start again once it is confirmed.",
                "সম্ভবত আপনার হাতে থাকা নগদের সীমা পূর্ণ হয়েছে। **ওয়ালেট** থেকে সংগ্রহ করা টাকা জমা দিন; নিশ্চিত হলে আবার অফার আসবে।"),
            (r, FaqTopic.Safety, "I had an accident. What should I do?", "দুর্ঘটনা ঘটেছে। কী করব?",
                "Get safe first. Then cancel the delivery with the reason **Accident** — before pickup the order goes to another rider and you go offline.",
                "আগে নিজেকে নিরাপদ করুন। তারপর **দুর্ঘটনা** কারণ দিয়ে ডেলিভারি বাতিল করুন — পিকআপের আগে হলে অর্ডারটি অন্য রাইডারের কাছে যাবে এবং আপনি অফলাইন হবেন।"),
            (r, FaqTopic.Wallet, "When are my earnings paid?", "আয় কখন পাব?",
                "Delivery earnings reach your wallet when the order is delivered. Withdraw to bKash, Nagad, Rocket or a bank account from **Wallet**.",
                "অর্ডার ডেলিভারি হলেই ডেলিভারির আয় ওয়ালেটে জমা হয়। **ওয়ালেট** থেকে বিকাশ, নগদ, রকেট বা ব্যাংক অ্যাকাউন্টে টাকা তুলুন।"),
            // everyone
            (all, FaqTopic.Account, "How do I change my password?", "পাসওয়ার্ড কীভাবে বদলাব?",
                "Open **Account** and choose **Change password**.",
                "**অ্যাকাউন্ট** খুলে **পাসওয়ার্ড বদলান** বেছে নিন।"),
            (all, FaqTopic.Other, "How do I contact Organic Option?", "অর্গানিক অপশনের সাথে কীভাবে যোগাযোগ করব?",
                "Tap the **help** icon at the top of any page and choose **Write to us**. You see our answer in the same conversation and get a notification.",
                "যেকোনো পাতার উপরে **সহায়তা** আইকন চেপে **আমাদের লিখুন** বেছে নিন। একই কথোপকথনে আমাদের উত্তর দেখতে পাবেন এবং নোটিফিকেশন পাবেন।"),
            // added with BR-82 / BR-83 (keep the order: the ids are counted)
            (c, FaqTopic.Orders, "How long does my cart keep the products?", "কার্ট কতক্ষণ পণ্য ধরে রাখে?",
                "For some minutes, the cart shows the time left. After that the products stay in your cart, but other customers can buy them too. Tap **Keep for me again** if they are still free.",
                "কয়েক মিনিট, কত সময় বাকি তা কার্টে দেখা যায়। এরপরও পণ্য কার্টে থাকে, তবে অন্য ক্রেতারাও কিনতে পারেন। তখনও পাওয়া গেলে **আবার রেখে দিন** চাপুন।"),
            (c, FaqTopic.Orders, "Can I change my order after placing it?", "অর্ডার দেওয়ার পর কি বদলানো যায়?",
                "An order cannot be edited. Until the shop confirms it you can cancel it for free and order again.",
                "অর্ডার সম্পাদনা করা যায় না। দোকান নিশ্চিত করার আগ পর্যন্ত বিনা খরচে বাতিল করে আবার অর্ডার করতে পারেন।"),
            (c, FaqTopic.Payments, "When do I get my money back?", "টাকা কখন ফেরত পাব?",
                "The refund of an accepted complaint is in your wallet at once. If a paid card order is cancelled, our team sends the money back to your card and you get a notification.",
                "অভিযোগ গৃহীত হলে টাকা সঙ্গে সঙ্গে আপনার ওয়ালেটে আসে। কার্ডে পরিশোধ করা অর্ডার বাতিল হলে আমাদের টিম কার্ডে টাকা ফেরত পাঠায় এবং আপনি নোটিফিকেশন পান।"),
            (c, FaqTopic.Delivery, "Can I follow my rider?", "রাইডার কোথায় আছে দেখা যায়?",
                "Yes. When the rider has your goods, open the order to see the map and the expected time. We tell you when the rider is close.",
                "হ্যাঁ। রাইডার পণ্য নেওয়ার পর অর্ডার খুললে ম্যাপ ও সম্ভাব্য সময় দেখা যায়। রাইডার কাছে এলে আমরা জানাই।"),
            (c, FaqTopic.Safety, "Is my card safe?", "আমার কার্ডের তথ্য কি নিরাপদ?",
                "Yes. You enter your card on the page of our payment partner. We never see or store the number. Our team never asks for a PIN or a one-time code.",
                "হ্যাঁ। কার্ডের তথ্য আপনি আমাদের পেমেন্ট পার্টনারের পাতায় দেন। আমরা নম্বর দেখি না, রাখিও না। আমাদের টিম কখনো পিন বা ওটিপি চায় না।"),
            (f, FaqTopic.Shop, "What does \"in customers' carts\" mean?", "\"ক্রেতাদের কার্টে\" মানে কী?",
                "So much is kept for customers who are shopping right now. It is still in your stock and becomes free by itself if they do not order.",
                "যেসব ক্রেতা এখন কেনাকাটা করছেন, তাঁদের জন্য এতটুকু ধরে রাখা আছে। এটি এখনো আপনার স্টকেই আছে এবং তাঁরা অর্ডার না করলে নিজে থেকেই মুক্ত হয়।"),
            (f, FaqTopic.Returns, "A customer sends goods back. What do I do?", "ক্রেতা পণ্য ফেরত দিলে কী করব?",
                "Open **Orders**, then **Complaints**. When the goods are back, tick what is good enough to sell again and confirm. It goes back into your stock.",
                "**অর্ডার** খুলে **অভিযোগ**-এ যান। পণ্য ফেরত এলে যেগুলো আবার বিক্রি করা যাবে সেগুলোতে টিক দিয়ে নিশ্চিত করুন। সেগুলো আবার স্টকে যোগ হবে।"),
            (f, FaqTopic.Safety, "Which goods may I not sell?", "কোন পণ্য বিক্রি করা যাবে না?",
                "Drugs, alcohol, wildlife, fish under a fishing ban, sick animals and anything else the law forbids. Our team checks new listings and blocks such goods.",
                "মাদক, মদ, বন্যপ্রাণী, নিষেধাজ্ঞার সময়ের মাছ, অসুস্থ পশুপাখি এবং আইনে নিষিদ্ধ অন্য সব কিছু। আমাদের টিম নতুন পণ্য দেখে এবং এমন পণ্য ব্লক করে।"),
            (r, FaqTopic.Wallet, "Why do I get no new offers?", "নতুন অফার আসছে না কেন?",
                "Check that you are online, that your location is on and that your cash in hand is below the limit in your wallet. Offers go to the nearest free rider, so wait close to the shops.",
                "দেখুন আপনি অনলাইনে আছেন কি না, লোকেশন চালু আছে কি না এবং হাতে নগদ ওয়ালেটে দেখানো সীমার নিচে কি না। কাছের খালি রাইডার আগে অফার পান, তাই দোকানের কাছে অপেক্ষা করুন।"),
            (r, FaqTopic.Delivery, "The customer does not answer. What now?", "ক্রেতা ফোন ধরছেন না। কী করব?",
                "Wait a few minutes and call again. If you still cannot hand over the order, end the delivery with the fitting reason. Our team takes care of the rest.",
                "কয়েক মিনিট অপেক্ষা করে আবার ফোন করুন। তারপরও দেওয়া না গেলে সঠিক কারণ দিয়ে ডেলিভারি শেষ করুন। বাকিটা আমাদের টিম দেখবে।"),
            (all, FaqTopic.Account, "Can I turn off notifications?", "বিজ্ঞপ্তি বন্ধ করা যায়?",
                "Yes. Open **Notifications**, then the settings, and choose the groups you want to hear about. The list still keeps everything.",
                "হ্যাঁ। **বিজ্ঞপ্তি** খুলে সেটিংসে গিয়ে কোন ধরনের খবর চান বেছে নিন। তালিকায় সবই থাকবে।"),
            (all, FaqTopic.Other, "When does customer service answer?", "কাস্টমার সার্ভিস কখন উত্তর দেয়?",
                "The help centre shows the hours of today. You can write at any time, we answer in the order the messages came. Accidents and safety problems come first.",
                "সহায়তা কেন্দ্রে সেবার সময় দেখা যায়। যেকোনো সময় লিখতে পারেন, আমরা ক্রম অনুযায়ী উত্তর দিই। দুর্ঘটনা ও নিরাপত্তার বিষয় আগে দেখি।")
        };
        return items.Select((x, i) => new FaqItem
        {
            Id = Id(21, i + 1),
            Audience = x.Audience,
            Topic = x.Topic,
            QuestionEn = x.QEn,
            QuestionBn = x.QBn,
            AnswerEn = x.AEn,
            AnswerBn = x.ABn,
            SortOrder = i + 1,
            IsPublished = true,
            CreatedBy = "SYSTEM",
            CreatedDateTime = SeedTime
        });
    }

    private const string CustomerTermsEn = """
        ## Who we are
        Organic Option connects you directly with local farmers. Each shop is run by its farmer; we provide the app, the payments and our own riders.

        ## Your account
        - Use your real name and a phone number you can be reached on — riders call it during delivery.
        - Keep your password private. You are responsible for orders placed from your account.

        ## Orders
        - You can buy from several shops at once. Each shop packs its own part. Shops close to each other go in one delivery: one charge and a small amount for each further shop. Goods of shops far from each other come as separate orders, each with its own delivery charge.
        - A shop has a few minutes to confirm your order. If it does not, the order is cancelled and nothing is charged.
        - Shops set their own prices. All prices are in Taka (৳) and include discounts; the total you confirm at checkout is final.

        ## Cancelling
        - You can cancel freely until a shop confirms the order.
        - After that you can ask for a cancellation; the shop or our team decides.
        - Once a rider has taken the order it can no longer be cancelled.

        ## Delivery
        - Give the rider the delivery code shown in your order only after you have the goods in hand.
        - Check fresh goods at the door. If something is wrong, report it from the order within 24 hours.

        ## Payment
        Cash on delivery or card. Card payments are processed by our payment partner; we never see or store your card number.

        ## Fair use
        Do not place fake orders, abuse riders or farmers, or misuse offers. We may suspend accounts that do.

        ## Changes
        We may update these terms; the date of the last change is shown on this page. Questions: Help centre → Contact us.
        """;

    private const string CustomerTermsBn = """
        ## আমরা কারা
        অর্গানিক অপশন আপনাকে সরাসরি স্থানীয় কৃষকদের সাথে যুক্ত করে। প্রতিটি দোকান চালান সংশ্লিষ্ট কৃষক; অ্যাপ, পেমেন্ট ও নিজস্ব রাইডার সেবা দিই আমরা।

        ## আপনার অ্যাকাউন্ট
        - আসল নাম ও সচল ফোন নম্বর ব্যবহার করুন — ডেলিভারির সময় রাইডার এই নম্বরে ফোন করেন।
        - পাসওয়ার্ড গোপন রাখুন। আপনার অ্যাকাউন্ট থেকে দেওয়া অর্ডারের দায় আপনার।

        ## অর্ডার
        - একসাথে কয়েকটি দোকান থেকে কিনতে পারেন। প্রতিটি দোকান নিজের অংশ প্যাক করে। কাছাকাছি দোকানের পণ্য এক ডেলিভারিতে আসে: একটি চার্জ, আর প্রতিটি বাড়তি দোকানের জন্য অল্প টাকা। দূরের দোকানের পণ্য আলাদা অর্ডার হিসেবে আসে, প্রতিটির নিজের ডেলিভারি চার্জ থাকে।
        - দোকান কয়েক মিনিটের মধ্যে অর্ডার নিশ্চিত না করলে অর্ডারটি বাতিল হয়, কোনো টাকা কাটা হয় না।
        - দাম ঠিক করে দোকান। সব দাম টাকায় (৳), ছাড়সহ দেখানো হয়; চেকআউটে আপনি যে মোট টাকা নিশ্চিত করেন সেটিই চূড়ান্ত।

        ## বাতিল করা
        - দোকান নিশ্চিত করার আগ পর্যন্ত আপনি সরাসরি বাতিল করতে পারেন।
        - এরপর বাতিলের অনুরোধ পাঠাতে পারেন; দোকান বা আমাদের টিম সিদ্ধান্ত নেয়।
        - রাইডার অর্ডারটি নেওয়ার পর আর বাতিল করা যায় না।

        ## ডেলিভারি
        - পণ্য হাতে পাওয়ার পরই অর্ডারে দেখানো ডেলিভারি কোডটি রাইডারকে দিন।
        - দরজায় দাঁড়িয়েই তাজা পণ্য দেখে নিন। কোনো সমস্যা হলে ২৪ ঘণ্টার মধ্যে অর্ডার থেকে জানান।

        ## পেমেন্ট
        ক্যাশ অন ডেলিভারি বা কার্ড। কার্ড পেমেন্ট আমাদের পেমেন্ট পার্টনার প্রসেস করে; আমরা আপনার কার্ড নম্বর দেখি না, সংরক্ষণও করি না।

        ## ন্যায্য ব্যবহার
        ভুয়া অর্ডার, রাইডার বা কৃষকের সাথে খারাপ আচরণ কিংবা অফারের অপব্যবহার করবেন না। এমন হলে আমরা অ্যাকাউন্ট স্থগিত করতে পারি।

        ## পরিবর্তন
        আমরা এই শর্তাবলি হালনাগাদ করতে পারি; সর্বশেষ পরিবর্তনের তারিখ এই পাতায় দেখানো হয়। প্রশ্ন থাকলে: সহায়তা কেন্দ্র → যোগাযোগ করুন।
        """;

    private const string FarmerTermsEn = """
        ## Selling on Organic Option
        - Sign up with your real name, your National ID (NID) and your farm details. Our team checks them before your shop goes live.
        - One shop per farmer. Keep the shop's address and map pin correct — riders pick up there.

        ## Products
        - Sell only what you grow or make yourself, honestly described, with real photos and the correct unit (kg, piece, dozen …).
        - Illegal or restricted goods are not allowed: drugs, alcohol, wildlife and its meat or parts, fish under a fishing ban (such as jatka), and anything else the law forbids. We block such listings and may close the shop.
        - Our team may correct a listing's title, description or category; you are notified of every change.

        ## Orders
        - Accept or reject each new order in time; orders without an answer are cancelled.
        - Pack fresh and cold goods quickly and hand them to the rider by the time shown on the order.
        - Hand over exactly what was ordered. If something has run out, reject the order instead of sending less.

        ## Complaints and fines
        - Customers can report problems within 24 hours of delivery. Answer every complaint honestly.
        - Where the shop is at fault, our team can refund the customer from the shop's earnings and add a fine. Repeated fines suspend the shop.

        ## Money
        - Your earning for an order (after the platform commission, if any) reaches your wallet when the order is delivered.
        - Withdraw to bKash, Nagad, Rocket or a bank account; our team reviews and pays each request.

        ## Changes
        We may update these terms and will tell you in the app. Questions: Help centre → Contact us.
        """;

    private const string FarmerTermsBn = """
        ## অর্গানিক অপশনে বিক্রি
        - আসল নাম, জাতীয় পরিচয়পত্র (এনআইডি) ও খামারের তথ্য দিয়ে নিবন্ধন করুন। দোকান চালুর আগে আমাদের টিম এগুলো যাচাই করে।
        - একজন কৃষকের একটি দোকান। দোকানের ঠিকানা ও ম্যাপের পিন সঠিক রাখুন — রাইডার সেখান থেকেই পণ্য নেন।

        ## পণ্য
        - শুধু নিজের উৎপাদিত বা তৈরি পণ্য বিক্রি করুন — সঠিক বর্ণনা, আসল ছবি ও সঠিক একক (কেজি, পিস, ডজন …) দিয়ে।
        - অবৈধ বা নিষিদ্ধ পণ্য বিক্রি করা যাবে না: মাদক, মদ, বন্যপ্রাণী ও এর মাংস বা অংশ, মাছ ধরার নিষেধাজ্ঞার আওতায় থাকা মাছ (যেমন জাটকা) এবং আইনে নিষিদ্ধ যেকোনো কিছু। এমন পণ্য আমরা ব্লক করি এবং দোকান বন্ধও করতে পারি।
        - আমাদের টিম পণ্যের নাম, বিবরণ বা ক্যাটাগরি সংশোধন করতে পারে; প্রতিটি পরিবর্তন আপনাকে জানানো হয়।

        ## অর্ডার
        - প্রতিটি নতুন অর্ডার সময়মতো গ্রহণ বা বাতিল করুন; উত্তর না দিলে অর্ডার বাতিল হয়ে যায়।
        - তাজা ও ঠান্ডা পণ্য দ্রুত প্যাক করে অর্ডারে দেখানো সময়ের মধ্যে রাইডারকে দিন।
        - যা অর্ডার হয়েছে ঠিক তা-ই দিন। কোনো পণ্য শেষ হয়ে গেলে কম না পাঠিয়ে অর্ডারটি বাতিল করুন।

        ## অভিযোগ ও জরিমানা
        - ডেলিভারির ২৪ ঘণ্টার মধ্যে ক্রেতা সমস্যা জানাতে পারেন। প্রতিটি অভিযোগের সৎ উত্তর দিন।
        - দোকানের দোষ হলে আমাদের টিম দোকানের আয় থেকে ক্রেতাকে টাকা ফেরত দিতে ও জরিমানা করতে পারে। বারবার জরিমানা হলে দোকান স্থগিত হয়।

        ## টাকা
        - অর্ডার ডেলিভারি হলে প্ল্যাটফর্ম কমিশন (যদি থাকে) বাদে আপনার আয় ওয়ালেটে জমা হয়।
        - বিকাশ, নগদ, রকেট বা ব্যাংক অ্যাকাউন্টে টাকা তুলুন; আমাদের টিম প্রতিটি অনুরোধ যাচাই করে পরিশোধ করে।

        ## পরিবর্তন
        আমরা এই শর্তাবলি হালনাগাদ করতে পারি এবং অ্যাপে জানিয়ে দেব। প্রশ্ন থাকলে: সহায়তা কেন্দ্র → যোগাযোগ করুন।
        """;

    private const string RiderTermsEn = """
        ## Riding with Organic Option
        - Sign up with your real name, National ID, date of birth and, for motor vehicles, a valid driving licence. Our team checks them before you can go online.
        - Keep the vehicle, bag and cold box (if any) you declare when you start a shift.

        ## Shifts and offers
        - Go online only when you can deliver. While you are online your location is shared with us to offer you nearby orders, and with the customer while you deliver their order.
        - An offer waits only a short time. Accept it only if you can pick it up now — declining is fine, accepting and then not delivering is not.

        ## Pickup and delivery
        - At the shop, check the items against the order before you leave.
        - Hand the order only to the customer (or the person they name) and ask for the delivery code shown in their app.
        - Keep cold goods in the cold box and deliver fresh goods without detours.

        ## Cash on delivery
        Collect the exact amount shown. Cash you collect counts as cash in hand; deposit it as asked in the app before you reach your cash limit, or new offers stop.

        ## Problems
        If you cannot finish a delivery, use **Cancel delivery** with the true reason (accident, wrong product, items lost). False reasons can lead to fines or the end of your account.

        ## Earnings
        Your delivery earnings reach your wallet when the order is delivered. Withdraw to bKash, Nagad, Rocket or a bank account.

        ## Safety
        Follow traffic laws, wear a helmet on a motorbike and never ride while using the phone. Your safety comes before any delivery.
        """;

    private const string RiderTermsBn = """
        ## অর্গানিক অপশনে রাইডার হিসেবে কাজ
        - আসল নাম, জাতীয় পরিচয়পত্র, জন্মতারিখ এবং মোটরযানের ক্ষেত্রে বৈধ ড্রাইভিং লাইসেন্স দিয়ে নিবন্ধন করুন। অনলাইন হওয়ার আগে আমাদের টিম এগুলো যাচাই করে।
        - শিফট শুরুর সময় যে যানবাহন, ব্যাগ ও কোল্ড বক্স (থাকলে) উল্লেখ করেন, সেগুলো সঙ্গে রাখুন।

        ## শিফট ও অফার
        - শুধু ডেলিভারি করতে পারলেই অনলাইন হোন। অনলাইন থাকার সময় কাছের অর্ডার দিতে আপনার অবস্থান আমাদের সাথে, আর ডেলিভারির সময় সংশ্লিষ্ট ক্রেতার সাথে শেয়ার হয়।
        - অফার অল্প সময়ের জন্য থাকে। এখনই পিকআপ করতে পারলে তবেই গ্রহণ করুন — ফিরিয়ে দেওয়া সমস্যা নয়, গ্রহণ করে ডেলিভারি না করা সমস্যা।

        ## পিকআপ ও ডেলিভারি
        - দোকান থেকে রওনা দেওয়ার আগে অর্ডারের সাথে পণ্য মিলিয়ে নিন।
        - অর্ডার শুধু ক্রেতা (বা তাঁর নির্ধারিত ব্যক্তি)-কে দিন এবং তাঁর অ্যাপে দেখানো ডেলিভারি কোডটি নিন।
        - ঠান্ডা পণ্য কোল্ড বক্সে রাখুন, তাজা পণ্য পথে কোথাও না থেমে পৌঁছে দিন।

        ## ক্যাশ অন ডেলিভারি
        অ্যাপে দেখানো সঠিক পরিমাণ টাকা নিন। সংগ্রহ করা টাকা আপনার হাতে থাকা নগদ হিসেবে গণ্য হয়; নগদের সীমায় পৌঁছানোর আগে অ্যাপের নির্দেশমতো জমা দিন, নইলে নতুন অফার বন্ধ হয়ে যাবে।

        ## সমস্যা হলে
        ডেলিভারি শেষ করতে না পারলে **ডেলিভারি বাতিল** থেকে সঠিক কারণ (দুর্ঘটনা, ভুল পণ্য, পণ্য হারানো) দিন। মিথ্যা কারণ দিলে জরিমানা বা অ্যাকাউন্ট বন্ধ হতে পারে।

        ## আয়
        অর্ডার ডেলিভারি হলে আপনার ডেলিভারি আয় ওয়ালেটে জমা হয়। বিকাশ, নগদ, রকেট বা ব্যাংক অ্যাকাউন্টে টাকা তুলুন।

        ## নিরাপত্তা
        ট্রাফিক আইন মানুন, মোটরবাইকে হেলমেট পরুন এবং চালানোর সময় ফোন ব্যবহার করবেন না। যেকোনো ডেলিভারির চেয়ে আপনার নিরাপত্তা বেশি জরুরি।
        """;

    private const string PrivacyEn = """
        ## What we collect
        - Account: name, phone number, e-mail, language and a profile photo if you add one.
        - Orders: delivery addresses with map pins, order history, reviews and complaints (with any photos you upload).
        - Farmers and riders: National ID, date of birth, driving licence and payout details, for verification and payments. ID numbers are stored encrypted and only our verification team sees them.
        - Location: a customer's location to show nearby shops (only while the app is open); a rider's location while they are online.

        ## How we use it
        - To run orders: the shop sees the items and the delivery area, the rider sees your name, phone and address for that delivery, and the customer sees the rider's position while the order is on its way.
        - To take payments and refunds through our payment partners. We never store card numbers.
        - To keep the market safe: verification, fraud checks, complaints and our legal duties.
        - To send order updates by notification and e-mail in your language.

        ## What we never do
        We do not sell your data, and we do not show it to other users beyond what a delivery needs.

        ## How long we keep it
        Order and payment records are kept as long as the law requires. Notifications are removed after a while. When you close your account your profile is deactivated, and you can ask us to delete personal data the law does not require us to keep.

        ## Your choices
        You can change your profile, addresses and language at any time, turn off location in your phone's settings, and close your account under Account → Close account.

        ## Contact
        Questions about your data: Help centre → Contact us.
        """;

    private const string PrivacyBn = """
        ## আমরা কী তথ্য সংগ্রহ করি
        - অ্যাকাউন্ট: নাম, ফোন নম্বর, ই-মেইল, ভাষা এবং প্রোফাইল ছবি (যদি দেন)।
        - অর্ডার: ম্যাপ পিনসহ ডেলিভারির ঠিকানা, অর্ডারের ইতিহাস, রিভিউ ও অভিযোগ (আপনার দেওয়া ছবিসহ)।
        - কৃষক ও রাইডার: যাচাই ও পেমেন্টের জন্য জাতীয় পরিচয়পত্র, জন্মতারিখ, ড্রাইভিং লাইসেন্স ও টাকা তোলার তথ্য। পরিচয়পত্রের নম্বর এনক্রিপ্ট করে রাখা হয় এবং শুধু আমাদের যাচাই টিম দেখতে পায়।
        - অবস্থান: কাছের দোকান দেখাতে ক্রেতার অবস্থান (শুধু অ্যাপ খোলা থাকলে); রাইডারের অবস্থান অনলাইন থাকার সময়।

        ## আমরা কীভাবে ব্যবহার করি
        - অর্ডার পরিচালনায়: দোকান পণ্য ও ডেলিভারির এলাকা দেখে, রাইডার ওই ডেলিভারির জন্য আপনার নাম, ফোন ও ঠিকানা দেখেন, আর অর্ডার পথে থাকার সময় ক্রেতা রাইডারের অবস্থান দেখেন।
        - পেমেন্ট পার্টনারের মাধ্যমে টাকা নেওয়া ও ফেরত দিতে। আমরা কখনো কার্ড নম্বর সংরক্ষণ করি না।
        - বাজার নিরাপদ রাখতে: যাচাই, প্রতারণা রোধ, অভিযোগ নিষ্পত্তি ও আইনি দায়িত্ব পালনে।
        - আপনার ভাষায় নোটিফিকেশন ও ই-মেইলে অর্ডারের খবর জানাতে।

        ## যা আমরা কখনো করি না
        আমরা আপনার তথ্য বিক্রি করি না এবং ডেলিভারির প্রয়োজনের বাইরে অন্য ব্যবহারকারীকে দেখাই না।

        ## কতদিন রাখি
        অর্ডার ও পেমেন্টের রেকর্ড আইনে যতদিন রাখা বাধ্যতামূলক ততদিন রাখা হয়। নোটিফিকেশন কিছুদিন পর মুছে ফেলা হয়। অ্যাকাউন্ট বন্ধ করলে প্রোফাইল নিষ্ক্রিয় হয়, আর আইনে রাখা বাধ্যতামূলক নয় এমন ব্যক্তিগত তথ্য মুছে ফেলার অনুরোধ আমাদের করতে পারেন।

        ## আপনার নিয়ন্ত্রণ
        যেকোনো সময় প্রোফাইল, ঠিকানা ও ভাষা বদলাতে পারেন, ফোনের সেটিংস থেকে লোকেশন বন্ধ করতে পারেন এবং অ্যাকাউন্ট → অ্যাকাউন্ট বন্ধ করুন থেকে অ্যাকাউন্ট বন্ধ করতে পারেন।

        ## যোগাযোগ
        আপনার তথ্য নিয়ে প্রশ্ন থাকলে: সহায়তা কেন্দ্র → যোগাযোগ করুন।
        """;

    private const string RefundEn = """
        ## Fresh goods (vegetables, fruit, fish, meat, dairy, eggs …)
        Fresh goods are not taken back. If something arrives spoiled, wrong or short, report it from the order within 24 hours with a photo. When the shop is at fault you get your money back for those items.

        ## Shelf-stable goods (grains, honey and oil, spices)
        These can also be sent back unopened within 24 hours of delivery. We arrange the pickup and refund you once the shop confirms it has them back.

        ## How refunds are paid
        - Cash on delivery: the amount is credited to your Organic Option wallet (Account → Wallet).
        - Card: back to the card or to your wallet — our team decides with you.

        ## Cancelled orders
        Orders cancelled before delivery are never charged. If you paid by card, the payment is refunded.

        ## Questions
        Open the order and tap **Report a problem**, or use Help centre → Contact us.
        """;

    private const string RefundBn = """
        ## তাজা পণ্য (সবজি, ফল, মাছ, মাংস, দুধ, ডিম …)
        তাজা পণ্য ফেরত নেওয়া হয় না। পণ্য নষ্ট, ভুল বা কম এলে ডেলিভারির ২৪ ঘণ্টার মধ্যে ছবিসহ অর্ডার থেকে জানান। দোকানের দোষ হলে ওই পণ্যের টাকা ফেরত পাবেন।

        ## দীর্ঘদিন ভালো থাকে এমন পণ্য (শস্য, মধু ও তেল, মসলা)
        এগুলো না খুলে ডেলিভারির ২৪ ঘণ্টার মধ্যে ফেরতও পাঠানো যায়। আমরা পণ্য নিয়ে আসার ব্যবস্থা করি এবং দোকান ফেরত পাওয়া নিশ্চিত করলে টাকা ফেরত দিই।

        ## কীভাবে টাকা ফেরত দেওয়া হয়
        - ক্যাশ অন ডেলিভারি: টাকা আপনার অর্গানিক অপশন ওয়ালেটে জমা হয় (অ্যাকাউন্ট → ওয়ালেট)।
        - কার্ড: কার্ডে বা আপনার ওয়ালেটে — আপনার সাথে কথা বলে আমাদের টিম সিদ্ধান্ত নেয়।

        ## বাতিল অর্ডার
        ডেলিভারির আগে বাতিল হওয়া অর্ডারের জন্য কোনো টাকা কাটা হয় না। কার্ডে পরিশোধ করে থাকলে টাকা ফেরত দেওয়া হয়।

        ## প্রশ্ন থাকলে
        অর্ডার খুলে **সমস্যা জানান** চাপুন, অথবা সহায়তা কেন্দ্র → যোগাযোগ করুন।
        """;

    private const string AboutEn = """
        ## Fresh food, straight from the farm
        Organic Option is a marketplace where Bangladeshi farmers sell their own produce directly to you — vegetables, fruit, fish, meat, dairy, honey, spices and more.

        ## How it works
        - Farmers open a verified shop and set their own prices.
        - You order from shops near you; every shop packs its part of the order.
        - Our own riders collect from the farms and bring it to your door, with cold boxes for chilled goods.

        ## Why it matters
        Farmers earn more when no middlemen take a share, and you get food harvested hours — not days — ago.
        """;

    private const string AboutBn = """
        ## খামার থেকে সরাসরি তাজা খাবার
        অর্গানিক অপশন এমন একটি বাজার যেখানে বাংলাদেশের কৃষকেরা নিজেদের উৎপাদিত পণ্য সরাসরি আপনার কাছে বিক্রি করেন — সবজি, ফল, মাছ, মাংস, দুধ, মধু, মসলা ও আরও অনেক কিছু।

        ## কীভাবে কাজ করে
        - কৃষকেরা যাচাইকৃত দোকান খোলেন এবং নিজেরাই দাম ঠিক করেন।
        - আপনি কাছের দোকান থেকে অর্ডার করেন; প্রতিটি দোকান অর্ডারের নিজের অংশ প্যাক করে।
        - আমাদের নিজস্ব রাইডার খামার থেকে পণ্য নিয়ে আপনার দরজায় পৌঁছে দেন, ঠান্ডা পণ্যের জন্য কোল্ড বক্সসহ।

        ## কেন জরুরি
        মাঝের লোক ভাগ না নিলে কৃষকের আয় বাড়ে, আর আপনি পান কয়েক দিন নয়, কয়েক ঘণ্টা আগে তোলা খাবার।
        """;
}
