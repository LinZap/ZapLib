using System;

namespace ZapLib.Utility
{
    /// <summary>
    /// 萬用的型態轉換與檢查輔助工具
    /// </summary>
    public static class Cast
    {
        /// <summary>
        /// 指定類別 T 判斷參數中的物件是否為該類別或衍生自該類別
        /// </summary>
        /// <typeparam name="T">指定類別</typeparam>
        /// <param name="obj">要判斷的物件</param>
        /// <returns>如果同類別將回傳 True 否則 False</returns>
        public static bool IsType<T>(object obj)
        {
            return obj == null ? CanBeNull(typeof(T)) :
                (obj is T || typeof(T).IsAssignableFrom(obj.GetType()));
        }

        /// <summary>
        /// 指定兩個物件判斷是否為同類別或衍生自同樣類別
        /// </summary>
        /// <param name="obj1">第一個要判斷的物件</param>
        /// <param name="obj2">第二個要判斷的物件</param>
        /// <returns>如果同類別將回傳 True 否則 False</returns>
        public static bool IsType(object obj1, object obj2)
        {
            if (obj1 == null && obj2 == null) return true;
            if (obj1 != null && obj2 == null) return CanBeNull(obj1.GetType());
            if (obj1 == null && obj2 != null) return CanBeNull(obj2.GetType());

            Type t1 = obj1.GetType();
            Type t2 = obj2.GetType();
            return t1.Equals(t2) || t2.IsAssignableFrom(t1) || t1.IsAssignableFrom(t2);
        }

        /// <summary>
        /// 判斷類別 t 是否可以被指定為 NULL
        /// </summary>
        /// <param name="t">指定類別</param>
        /// <returns>如果可以被指定為 NULL 將回傳 True 否則 False</returns>
        public static bool CanBeNull(Type t) => !t.IsValueType || (Nullable.GetUnderlyingType(t) != null);

        /// <summary>
        /// 將參數中的物件轉換成明確型態 T，轉換不過或為 null/DBNull 則回傳指定預設值 <paramref name="def_val"/>
        /// </summary>
        /// <typeparam name="T">指定型態</typeparam>
        /// <param name="obj">要轉換的物件</param>
        /// <param name="def_val">指定預設值</param>
        /// <returns>轉換過後的數值，如果轉換不過則回傳預設值</returns>
        public static T To<T>(object obj, T def_val = default)
        {
            if (obj == null || obj == DBNull.Value) return def_val;
            if (obj is T direct) return direct;

            Type targetType = typeof(T);
            Type underlyingType = Nullable.GetUnderlyingType(targetType);
            Type effectiveType = underlyingType ?? targetType;

            if (effectiveType.IsEnum)
            {
                if (TryParseEnum(obj, effectiveType, out object enumVal))
                {
                    return (T)enumVal;
                }
                return def_val;
            }

            try
            {
                return (T)Convert.ChangeType(obj, effectiveType);
            }
            catch
            {
                return def_val;
            }
        }

        /// <summary>
        /// 將參數中的物件轉換成指定型態，轉換不過則回傳該型態的預設值
        /// </summary>
        /// <param name="obj">要轉換的物件</param>
        /// <param name="targetType">指定型態</param>
        /// <returns>轉換過後的數值，如果轉換不過則回傳預設值</returns>
        public static object To(object obj, Type targetType)
        {
            if (targetType == null) return null;

            Type underlyingType = Nullable.GetUnderlyingType(targetType);
            object fallbackDefault = underlyingType != null || !targetType.IsValueType
                ? null
                : Activator.CreateInstance(targetType);

            if (obj == null || obj == DBNull.Value) return fallbackDefault;
            if (targetType.IsInstanceOfType(obj)) return obj;

            Type effectiveType = underlyingType ?? targetType;

            if (effectiveType.IsEnum)
            {
                return TryParseEnum(obj, effectiveType, out object enumVal) ? enumVal : fallbackDefault;
            }

            try
            {
                return Convert.ChangeType(obj, effectiveType);
            }
            catch
            {
                return fallbackDefault;
            }
        }

        /// <summary>
        /// 將參數中的物件轉換成特定枚舉類型，轉換不過或枚舉中不存在則回傳預設值
        /// </summary>
        /// <typeparam name="T">特定枚舉類型 T</typeparam>
        /// <param name="obj">要轉換的物件</param>
        /// <param name="def_val">枚舉的預設值</param>
        /// <returns>轉換過後的數值，轉換不過或枚舉中不存在則回傳預設值</returns>
        public static T ToEnum<T>(object obj, T def_val = default) where T : Enum
        {
            return TryParseEnum(obj, typeof(T), out object enumVal) ? (T)enumVal : def_val;
        }

        /// <summary>
        /// 將參數中的物件轉換成指定枚舉型態，轉換不過或枚舉中不存在則回傳預設值
        /// </summary>
        /// <param name="obj">要轉換的物件</param>
        /// <param name="targetType">特定枚舉類型</param>
        /// <returns>轉換過後的數值，轉換不過或枚舉中不存在則回傳預設值</returns>
        public static object ToEnum(object obj, Type targetType)
        {
            if (targetType == null) return null;
            if (!targetType.IsEnum) return obj;
            if (TryParseEnum(obj, targetType, out object enumVal)) return enumVal;
            return targetType.IsValueType ? Activator.CreateInstance(targetType) : null;
        }

        private static bool TryParseEnum(object obj, Type enumType, out object result)
        {
            result = null;
            if (obj == null || obj == DBNull.Value) return false;
            try
            {
                object parsed = Enum.Parse(enumType, obj.ToString());
                if (Enum.IsDefined(enumType, parsed))
                {
                    result = parsed;
                    return true;
                }
            }
            catch
            {
                // Ignore parse error and fall through to false
            }
            return false;
        }
    }
}
