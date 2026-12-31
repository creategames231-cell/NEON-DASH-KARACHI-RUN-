"""Every line spoken in Karachi Run. Writes talk.json (read by the Unity builder) and is read by voices.py.

A talk is one or two lines. Each line: who | subtitle in Roman Urdu | the same in Urdu script | the same in Hindi script.
The two scripts are only for the voice makers: spoken street Urdu is the same in both.
A recording of your own replaces a made voice: put it in Assets/NeonDash/Audio/Voice under the same file name.
"""
import json, os
H, P, C, F, R, U, A = 'Hero', 'Police', 'ChaiWala', 'FruitWala', 'Rickshaw', 'Uncle', 'Aunty'
T = []
def t(topic, *lines): T.append((topic, lines))

t('ChaseStart', (P, 'Oye ruk! Aaj nahi bachay ga tu!', 'اوئے رک! آج نہیں بچے گا تو!', 'ओए रुक! आज नहीं बचेगा तू!'), (H, 'Pakro agar pakar saktay ho!', 'پکڑو اگر پکڑ سکتے ہو!', 'पकड़ो अगर पकड़ सकते हो!'))
t('ChaseStart', (P, 'Oye! Bus par kya likh raha hai?', 'اوئے! بس پر کیا لکھ رہا ہے؟', 'ओए! बस पर क्या लिख रहा है?'), (H, 'Kuch nahi sir, bas art hai!', 'کچھ نہیں سر، بس آرٹ ہے!', 'कुछ नहीं सर, बस आर्ट है!'))
t('ChaseStart', (P, 'Ruk ja beta, warna acha nahi hoga!', 'رک جا بیٹا، ورنہ اچھا نہیں ہوگا!', 'रुक जा बेटा, वरना अच्छा नहीं होगा!'), (H, 'Pehlay pakar toh lo!', 'پہلے پکڑ تو لو!', 'पहले पकड़ तो लो!'))
t('ChaseStart', (P, 'Phir tu? Aaj toh thanay chalay ga!', 'پھر تو؟ آج تو تھانے چلے گا!', 'फिर तू? आज तो थाने चलेगा!'), (H, 'Aaj nahi sir, kal aa jaoon ga!', 'آج نہیں سر، کل آ جاؤں گا!', 'आज नहीं सर, कल आ जाऊँगा!'))

t('PoliceClose', (H, 'Yaar yeh police peechay hi par gayi!', 'یار یہ پولیس پیچھے ہی پڑ گئی!', 'यार ये पुलिस पीछे ही पड़ गई!'))
t('PoliceClose', (P, 'Ab aaya na haath mein!', 'اب آیا نا ہاتھ میں!', 'अब आया ना हाथ में!'))
t('PoliceClose', (P, 'Bas beta, khel khatam!', 'بس بیٹا، کھیل ختم!', 'बस बेटा, खेल ख़तम!'), (H, 'Abhi kahan sir!', 'ابھی کہاں سر!', 'अभी कहाँ सर!'))
t('PoliceClose', (H, 'Aray baap ray, itna paas!', 'ارے باپ رے، اتنا پاس!', 'अरे बाप रे, इतना पास!'))

t('LastChance', (P, 'Ek qadam aur, phir tu gaya!', 'ایک قدم اور، پھر تو گیا!', 'एक क़दम और, फिर तू गया!'))
t('LastChance', (H, 'Ya Allah, bas is baar bacha lay!', 'یا اللہ، بس اس بار بچا لے!', 'या अल्लाह, बस इस बार बचा ले!'))

t('PoliceGone', (H, 'Uff! Baal baal bach gaya!', 'اف! بال بال بچ گیا!', 'उफ़! बाल बाल बच गया!'), (P, 'Ruk ja! Agli baar nahi bachay ga!', 'رک جا! اگلی بار نہیں بچے گا!', 'रुक जा! अगली बार नहीं बचेगा!'))
t('PoliceGone', (P, 'Hai Allah, meri saans!', 'ہائے اللہ، میری سانس!', 'हाय अल्लाह, मेरी साँस!'), (H, 'Sir, thori exercise kiya karein!', 'سر، تھوڑی ایکسرسائز کیا کریں!', 'सर, थोड़ी एक्सरसाइज़ किया करें!'))
t('PoliceGone', (H, 'Lagta hai thak gaye sir!', 'لگتا ہے تھک گئے سر!', 'लगता है थक गए सर!'))

t('NearMiss', (H, 'Uff! Bach gaya!', 'اف! بچ گیا!', 'उफ़! बच गया!'))
t('NearMiss', (H, 'Aray! Itna qareeb!', 'ارے! اتنا قریب!', 'अरे! इतना क़रीब!'))
t('NearMiss', (R, 'Aray bhai, dekh ke!', 'ارے بھائی، دیکھ کے!', 'अरे भाई, देख के!'))
t('NearMiss', (R, 'Marnay ka shauq hai kya?', 'مرنے کا شوق ہے کیا؟', 'मरने का शौक़ है क्या?'), (H, 'Maaf karna bhai!', 'معاف کرنا بھائی!', 'माफ़ करना भाई!'))
t('NearMiss', (H, 'Ammi ki duaen kaam aa gayin!', 'امی کی دعائیں کام آ گئیں!', 'अम्मी की दुआएँ काम आ गईं!'))

t('NakaAhead', (P, 'Ruko bhai! Aagay checking hai!', 'رکو بھائی! آگے چیکنگ ہے!', 'रुको भाई! आगे चेकिंग है!'))
t('NakaAhead', (P, 'Kidhar bhaag rahay ho?', 'کدھر بھاگ رہے ہو؟', 'किधर भाग रहे हो?'), (H, 'Ghar ja raha hoon sir!', 'گھر جا رہا ہوں سر!', 'घर जा रहा हूँ सर!'))
t('NakaAhead', (P, 'Naka laga hai, ruk jao!', 'ناکہ لگا ہے، رک جاؤ!', 'नाका लगा है, रुक जाओ!'))
t('NakaAhead', (P, 'Shanakhti card dikhao!', 'شناختی کارڈ دکھاؤ!', 'शनाख़्ती कार्ड दिखाओ!'), (H, 'Ghar bhool aaya sir!', 'گھر بھول آیا سر!', 'घर भूल आया सर!'))

t('NakaEscaped', (P, 'Aray! Nikal gaya haath se!', 'ارے! نکل گیا ہاتھ سے!', 'अरे! निकल गया हाथ से!'))
t('NakaEscaped', (P, 'Pakro usay! Bhaag gaya!', 'پکڑو اسے! بھاگ گیا!', 'पकड़ो उसे! भाग गया!'), (H, 'Khuda hafiz sir!', 'خدا حافظ سر!', 'ख़ुदा हाफ़िज़ सर!'))
t('NakaEscaped', (H, 'Naka? Kaunsa naka?', 'ناکہ؟ کون سا ناکہ؟', 'नाका? कौन सा नाका?'))

t('Caught', (P, 'Pakra gaya! Chalo thanay!', 'پکڑا گیا! چلو تھانے!', 'पकड़ा गया! चलो थाने!'), (H, 'Sir, pehlay ek cup chai ho jaye?', 'سر، پہلے ایک کپ چائے ہو جائے؟', 'सर, पहले एक कप चाय हो जाए?'))
t('Caught', (P, 'Bohat bhaga tu! Ab aaram kar!', 'بہت بھاگا تو! اب آرام کر!', 'बहुत भागा तू! अब आराम कर!'), (H, 'Ammi ko mat batana!', 'امی کو مت بتانا!', 'अम्मी को मत बताना!'))
t('Caught', (P, 'Kaha tha na, nahi bachay ga!', 'کہا تھا نا، نہیں بچے گا!', 'कहा था ना, नहीं बचेगा!'))

t('ChaiStall', (C, 'Boss! Ek cup chai peetay jao!', 'باس! ایک کپ چائے پیتے جاؤ!', 'बॉस! एक कप चाय पीते जाओ!'), (H, 'Baad mein bhai, abhi jaan bachani hai!', 'بعد میں بھائی، ابھی جان بچانی ہے!', 'बाद में भाई, अभी जान बचानी है!'))
t('ChaiStall', (C, 'Chai garam hai bhai!', 'چائے گرم ہے بھائی!', 'चाय गरम है भाई!'))
t('ChaiStall', (C, 'Aray ruk jao, chai toh peetay jao!', 'ارے رک جاؤ، چائے تو پیتے جاؤ!', 'अरे रुक जाओ, चाय तो पीते जाओ!'))
t('ChaiStall', (C, 'Garma garam doodh patti!', 'گرما گرم دودھ پتی!', 'गरमा गरम दूध पत्ती!'), (H, 'Meri taraf se udhaar!', 'میری طرف سے ادھار!', 'मेरी तरफ़ से उधार!'))
t('ChaiStall', (C, 'Bhai, pichla udhaar toh detay jao!', 'بھائی، پچھلا ادھار تو دیتے جاؤ!', 'भाई, पिछला उधार तो देते जाओ!'), (H, 'Kal pakka!', 'کل پکا!', 'कल पक्का!'))

t('FruitStall', (F, 'Meethay aam lay lo, meethay aam!', 'میٹھے آم لے لو، میٹھے آم!', 'मीठे आम ले लो, मीठे आम!'))
t('FruitStall', (F, 'Taaza kela, sasta kela!', 'تازہ کیلا، سستا کیلا!', 'ताज़ा केला, सस्ता केला!'))
t('FruitStall', (F, 'Aray meri rehri bacha ke!', 'ارے میری ریڑھی بچا کے!', 'अरे मेरी रेहड़ी बचा के!'), (H, 'Fikar na karo chacha!', 'فکر نہ کرو چاچا!', 'फ़िकर ना करो चाचा!'))

t('RickshawStand', (R, 'Aao bhai, Saddar chaltay hain!', 'آؤ بھائی، صدر چلتے ہیں!', 'आओ भाई, सदर चलते हैं!'), (H, 'Aaj paidal hi theek hoon!', 'آج پیدل ہی ٹھیک ہوں!', 'आज पैदल ही ठीक हूँ!'))
t('RickshawStand', (R, 'Meter se chaloon ga bhai!', 'میٹر سے چلوں گا بھائی!', 'मीटर से चलूँगा भाई!'))

t('Street', (U, 'Yeh Karachi ki traffic hai bhai!', 'یہ کراچی کی ٹریفک ہے بھائی!', 'ये कराची की ट्रैफ़िक है भाई!'))
t('Street', (U, 'Beta araam se bhaago!', 'بیٹا آرام سے بھاگو!', 'बेटा आराम से भागो!'), (H, 'Araam se? Police peechay hai!', 'آرام سے؟ پولیس پیچھے ہے!', 'आराम से? पुलिस पीछे है!'))
t('Street', (U, 'Allah khair karay!', 'اللہ خیر کرے!', 'अल्लाह ख़ैर करे!'))
t('Street', (A, 'Haye Allah, yeh kaun hai?', 'ہائے اللہ، یہ کون ہے؟', 'हाय अल्लाह, ये कौन है?'))
t('Street', (A, 'Aray larkay, sambhal ke!', 'ارے لڑکے، سنبھل کے!', 'अरे लड़के, संभल के!'), (H, 'Ji aunty, maaf kar dein!', 'جی آنٹی، معاف کر دیں!', 'जी आंटी, माफ़ कर दें!'))
t('Street', (U, 'Aaj kal ke larkay, tauba!', 'آج کل کے لڑکے، توبہ!', 'आज कल के लड़के, तौबा!'))

t('RainStart', (C, 'Aray bhai, baarish shuru ho gayi!', 'ارے بھائی، بارش شروع ہو گئی!', 'अरे भाई, बारिश शुरू हो गई!'), (H, 'Ab raincoat kahan se laoon?', 'اب رین کوٹ کہاں سے لاؤں؟', 'अब रेनकोट कहाँ से लाऊँ?'))
t('RainStart', (H, 'Sarak toh sabun ban gayi hai!', 'سڑک تو صابن بن گئی ہے!', 'सड़क तो साबुन बन गई है!'))
t('RainStart', (U, 'Do boond gireen, aur bijli gayi!', 'دو بوند گریں، اور بجلی گئی!', 'दो बूँद गिरीं, और बिजली गई!'))
t('ColdStart', (H, 'Itni thand! Jacket ghar bhool aaya!', 'اتنی ٹھنڈ! جیکٹ گھر بھول آیا!', 'इतनी ठंड! जैकेट घर भूल आया!'))
t('ColdStart', (U, 'Karachi mein bhi sardi aa gayi!', 'کراچی میں بھی سردی آ گئی!', 'कराची में भी सर्दी आ गई!'))
t('HotStart', (H, 'Uff, yeh garmi maar daalay gi!', 'اف، یہ گرمی مار ڈالے گی!', 'उफ़, ये गर्मी मार डालेगी!'))
t('HotStart', (U, 'Beta, pani pee lo! Loo chal rahi hai!', 'بیٹا، پانی پی لو! لو چل رہی ہے!', 'बेटा, पानी पी लो! लू चल रही है!'))
t('HotCoat', (H, 'Is garmi mein coat? Pagal hoon main!', 'اس گرمی میں کوٹ؟ پاگل ہوں میں!', 'इस गर्मी में कोट? पागल हूँ मैं!'))
t('RainReady', (H, 'Baarish? Apna raincoat zindabad!', 'بارش؟ اپنا رین کوٹ زندہ باد!', 'बारिश? अपना रेनकोट ज़िंदाबाद!'))
t('ColdReady', (H, 'Jacket pehni hai, ab thand kya karay gi!', 'جیکٹ پہنی ہے، اب ٹھنڈ کیا کرے گی!', 'जैकेट पहनी है, अब ठंड क्या करेगी!'))
t('WearRaincoat', (H, 'Ab aayi na baat! Baarish se bach gaya.', 'اب آئی نا بات! بارش سے بچ گیا۔', 'अब आई ना बात! बारिश से बच गया।'))
t('WearJacket', (H, 'Ab aayi na baat! Thand ki chutti!', 'اب آئی نا بات! ٹھنڈ کی چھٹی!', 'अब आई ना बात! ठंड की छुट्टी!'))
t('CoatOff', (H, 'Ahh, ab hawa lagi!', 'آہ، اب ہوا لگی!', 'आह, अब हवा लगी!'))

t('ManyCoins', (H, 'Wah! Aaj toh paisay hi paisay!', 'واہ! آج تو پیسے ہی پیسے!', 'वाह! आज तो पैसे ही पैसे!'))
t('ManyCoins', (H, 'Eidi mil gayi bhai!', 'عیدی مل گئی بھائی!', 'ईदी मिल गई भाई!'))
t('ManyCoins', (H, 'Aaj biryani pakki!', 'آج بریانی پکی!', 'आज बिरयानी पक्की!'))
t('GoodJump', (H, 'Yeh hui na baat!', 'یہ ہوئی نا بات!', 'ये हुई ना बात!'))
t('GoodJump', (H, 'Kya chalaang thi!', 'کیا چھلانگ تھی!', 'क्या छलाँग थी!'))
t('GoodJump', (H, 'Olympics walay kahan hain?', 'اولمپکس والے کہاں ہیں؟', 'ओलंपिक्स वाले कहाँ हैं?'))
t('Jetpack', (H, 'Ab pakar ke dikhao!', 'اب پکڑ کے دکھاؤ!', 'अब पकड़ के दिखाओ!'))
t('Jetpack', (P, 'Oye! Neechay utar!', 'اوئے! نیچے اتر!', 'ओए! नीचे उतर!'), (H, 'Oopar aa jao sir!', 'اوپر آ جاؤ سر!', 'ऊपर आ जाओ सर!'))
t('SpeedChai', (H, 'Karak chai ka kamaal dekho!', 'کڑک چائے کا کمال دیکھو!', 'कड़क चाय का कमाल देखो!'))
t('SpeedChai', (H, 'Chai pee li, ab koi nahi rok sakta!', 'چائے پی لی، اب کوئی نہیں روک سکتا!', 'चाय पी ली, अब कोई नहीं रोक सकता!'))
t('Saved', (H, 'Shukar hai, dhaal thi!', 'شکر ہے، ڈھال تھی!', 'शुक्र है, ढाल थी!'))

t('PedestrianCrossing', (U, 'Rukna bhai, main guzar jaoon!', 'رکنا بھائی، میں گزر جاؤں!', 'रुकना भाई, मैं गुज़र जाऊँ!'))
t('PedestrianCrossing', (H, 'Chacha, side pe!', 'چاچا، سائیڈ پہ!', 'चाचा, साइड पे!'))
t('CartCrossing', (F, 'Hatna bhai, rehri aa rahi hai!', 'ہٹنا بھائی، ریڑھی آ رہی ہے!', 'हटना भाई, रेहड़ी आ रही है!'))
t('FastBike', (R, 'Hat jao, brake nahi hai!', 'ہٹ جاؤ، بریک نہیں ہے!', 'हट जाओ, ब्रेक नहीं है!'))
t('FastBike', (H, 'Oye, one way hai yeh!', 'اوئے، ون وے ہے یہ!', 'ओए, वन वे है ये!'))
t('BusStopping', (U, 'Chalo chalo, Saddar, Tower!', 'چلو چلو، صدر، ٹاور!', 'चलो चलो, सदर, टावर!'))
t('LaneRickshaw', (U, 'Rickshaw side pe laga!', 'رکشہ سائیڈ پہ لگا!', 'रिक्शा साइड पे लगा!'))
t('LaneRickshaw', (H, 'Indicator toh day detay!', 'انڈیکیٹر تو دے دیتے!', 'इंडिकेटर तो दे देते!'))

count, talks = {}, []
for topic, lines in T:
    n = count[topic] = count.get(topic, 0) + 1
    talks.append(dict(topic=topic, lines=[dict(id=f'{topic}_{n}{"ab"[i]}', who=w, text=r, urdu=u, hindi=h) for i, (w, r, u, h) in enumerate(lines)]))

if __name__ == '__main__':
    here = os.path.dirname(os.path.abspath(__file__))
    json.dump(dict(talks=talks), open(os.path.join(here, 'talk.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    print(len(talks), 'talks', sum(len(x['lines']) for x in talks), 'lines', len(count), 'topics')
