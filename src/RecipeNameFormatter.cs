using System;
using System.Collections.Generic;
using System.Text;

namespace OC2CustomOrderMod.Discovery
{
    /// <summary>
    /// 将 OrderDefinitionNode 的内部英文资源名映射为易读的简体中文展示名称（同时保留原名用于精准核对）。
    /// </summary>
    public static class RecipeNameFormatter
    {
        public static string FormatDisplayName(string rawName)
        {
            // 字典初始化失败也不能中断发现关卡或生成订单。
            try { return RecipeTranslations.FormatDisplayName(rawName); }
            catch (Exception) { return string.IsNullOrEmpty(rawName) ? "未知菜谱" : rawName; }
        }
    }

    internal static class RecipeTranslations
    {
        private static readonly Dictionary<string, string> TokenMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // 主菜系 / 载体
            { "Sushi", "寿司" },
            { "Sashimi", "刺身" },
            { "Salad", "沙拉" },
            { "Burger", "汉堡" },
            { "Pizza", "披萨" },
            { "Pasta", "意面" },
            { "Burrito", "卷饼" },
            { "Cake", "蛋糕" },
            { "Pancake", "松饼" },
            { "Steamed", "蒸" },
            { "Steamer", "蒸笼" },
            { "Dumpling", "饺子" },
            { "Bun", "包子" },
            { "Soup", "汤" },
            { "Smoothie", "冰沙" },
            { "Kebab", "烤串" },
            { "Skewer", "烤串" },
            { "Wok", "炒锅" },
            { "StirFry", "炒饭/炒菜" },
            { "Hotpot", "火锅" },
            { "Hotdog", "热狗" },
            { "Donut", "甜甜圈" },
            { "Doughnut", "甜甜圈" },
            { "IceCream", "冰淇淋" },
            { "Float", "漂浮饮" },
            { "Roast", "烤肉餐" },
            { "Breakfast", "早餐" },
            { "FryUp", "英式早餐" },
            { "Taco", "塔可" },
            { "FishAndChips", "炸鱼薯条" },
            { "Chips", "薯条" },
            { "Fries", "薯条" },
            { "Pie", "派" },
            { "Pudding", "布丁" },
            { "RoastDinner", "烤肉大餐" },
            { "Platter", "拼盘" },
            { "Drinks", "饮料" },
            { "Drink", "饮料" },
            { "Coffee", "咖啡" },
            { "Tea", "茶" },
            { "HotChocolate", "热可可" },
            { "Bento", "便当" },
            { "Mooncake", "月饼" },
            { "FruitPlatter", "果盘" },
            { "Smore", "棉花糖夹心" },
            { "Smores", "棉花糖夹心" },
            { "Marshmallow", "棉花糖" },
            { "Biscuit", "饼干" },
            { "Cookie", "曲奇" },
            { "Gingerbread", "姜饼" },

            // 食材
            { "Fish", "鱼" },
            { "Prawn", "虾" },
            { "Shrimp", "虾" },
            { "Salmon", "三文鱼" },
            { "Cucumber", "黄瓜" },
            { "Lettuce", "生菜" },
            { "Tomato", "番茄" },
            { "Cheese", "芝士" },
            { "Meat", "牛肉" },
            { "Beef", "牛肉" },
            { "Chicken", "鸡肉" },
            { "Pork", "猪肉" },
            { "Turkey", "火鸡" },
            { "Bacon", "培根" },
            { "Sausage", "香肠" },
            { "Pepperoni", "意式腊肠" },
            { "Ham", "火腿" },
            { "Steak", "牛排" },
            { "Egg", "鸡蛋" },
            { "Rice", "米饭" },
            { "Noodle", "面条" },
            { "Noodles", "面条" },
            { "Seaweed", "海苔" },
            { "Mushroom", "蘑菇" },
            { "Onion", "洋葱" },
            { "Potato", "土豆" },
            { "Carrot", "胡萝卜" },
            { "Broccoli", "西兰花" },
            { "Bean", "豆子" },
            { "Beans", "烤豆" },
            { "Bread", "面包" },
            { "Toast", "吐司" },
            { "Tortilla", "玉米饼" },
            { "Dough", "面团" },
            { "Flour", "面粉" },
            { "Honey", "蜂蜜" },
            { "Chocolate", "巧克力" },
            { "Choc", "巧克力" },
            { "Strawberry", "草莓" },
            { "Blueberry", "蓝莓" },
            { "Banana", "香蕉" },
            { "Pineapple", "菠萝" },
            { "Orange", "橙子" },
            { "Watermelon", "西瓜" },
            { "Melon", "甜瓜" },
            { "Apple", "苹果" },
            { "Berry", "浆果" },
            { "Nut", "坚果" },
            { "Nuts", "坚果" },
            { "Almond", "杏仁" },
            { "Walnut", "核桃" },
            { "Ketchup", "番茄酱" },
            { "Mustard", "芥末酱" },
            { "Sauce", "酱" },
            { "Cream", "奶油" },
            { "Milk", "牛奶" },
            { "Sugar", "糖" },
            { "Plain", "原味" },
            { "Classic", "经典" },
            { "Deluxe", "豪华" },
            { "Special", "特色" },
            { "Combo", "套餐" },
            { "Double", "双层" },
            { "Mixed", "混合" },
            { "Veggie", "素食" },
            { "Veg", "蔬菜" },
            { "Fried", "油炸" },
            { "Boiled", "水煮" },
            { "Baked", "烘焙" },
            { "Grilled", "炙烤" },
            { "Chopped", "切配" },
            { "Soda", "汽水" },
            { "Cola", "可乐" },
            { "Lemon", "柠檬" },
            { "Lime", "青柠" },
            { "Mint", "薄荷" },
            { "Chili", "辣椒" },
            { "Pepper", "彩椒" },
            { "Corn", "玉米" },
            { "Cabbage", "卷心菜" },
            { "Radish", "萝卜" },
            { "Lotus", "莲藕" },
            { "Bamboo", "竹笋" },
            { "Tofu", "豆腐" },
            { "SodaBlue", "蓝汽水" },
            { "SodaRed", "红汽水" },
            { "SodaGreen", "绿汽水" },
            { "SodaYellow", "黄汽水" },
            { "Green", "绿色" },
            { "Red", "红色" },
            { "Blue", "蓝色" },
            { "Yellow", "黄色" },
            { "Pink", "粉色" },
            { "White", "白色" },
            { "Black", "黑色" }
        };

        private static readonly HashSet<string> IgnoredPrefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Order", "Recipe", "Node", "Meal", "Dish", "OC2", "DLC", "Level"
        };

        /// <summary>
        /// 把内部资产名转成易读中文标签，若无匹配词根则保留清晰分词后的原名。
        /// </summary>
        public static string FormatDisplayName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName))
                return "未知菜谱";

            List<string> tokens = SplitTokens(rawName);
            List<string> translated = new List<string>();
            int matchedCount = 0;

            for (int i = 0; i < tokens.Count; i++)
            {
                string tok = tokens[i];
                if (string.IsNullOrEmpty(tok))
                    continue;
                if (i == 0 && IgnoredPrefixes.Contains(tok))
                    continue;

                string cn;
                // 优先识别 FishAndChips、IceCream 等复合词。
                int length = Math.Min(3, tokens.Count - i);
                while (length > 1 && !TokenMap.ContainsKey(string.Concat(tokens.GetRange(i, length).ToArray())))
                    length--;
                if (length > 1)
                {
                    tok = string.Concat(tokens.GetRange(i, length).ToArray());
                    i += length - 1;
                }
                if (TokenMap.TryGetValue(tok, out cn))
                {
                    translated.Add(cn);
                    matchedCount++;
                }
                else
                {
                    translated.Add(tok);
                }
            }

            if (translated.Count == 0)
                return rawName;

            if (matchedCount == 0)
                return rawName;

            return string.Join(" · ", translated.ToArray());
        }

        private static List<string> SplitTokens(string raw)
        {
            List<string> result = new List<string>();
            StringBuilder cur = new StringBuilder();
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '_' || c == '-' || c == ' ' || c == '.')
                {
                    if (cur.Length > 0)
                    {
                        result.Add(cur.ToString());
                        cur.Length = 0;
                    }
                    continue;
                }

                // 驼峰拆分：如 FishBurger -> Fish, Burger
                if (cur.Length > 0 && char.IsUpper(c) && char.IsLower(cur[cur.Length - 1]))
                {
                    result.Add(cur.ToString());
                    cur.Length = 0;
                }
                cur.Append(c);
            }
            if (cur.Length > 0)
                result.Add(cur.ToString());
            return result;
        }
    }
}
