using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rakushu.Domain.Entities.Subscriptions.Entitlement;

public enum LimitUnit
{
	Video = 1,
	// Hajime - 初め
	// 3 videos / total
	//
	// Manabu - 学ぶ
	// 5 videos / day
	//
	// Jōtatsu - 上達
	// 10 videos / day


	Chat = 2,
	// Hajime - 初め
	// 30 chats / total
	//
	// Manabu - 学ぶ
	// 100 chats / day
	//
	// Jōtatsu - 上達
	// 500 chats / day


	Quiz = 3,
	// Hajime - 初め
	// 3 quizzes / total
	//
	// Manabu - 学ぶ
	// 5 quizzes / day
	//
	// Jōtatsu - 上達
	// 10 quizzes / day


	ShadowingMaterial = 4,
	// Hajime - 初め
	// 3 shadowing materials / total
	//
	// Manabu - 学ぶ
	// 5 shadowing materials / day
	//
	// Jōtatsu - 上達
	// 10 shadowing materials / day

	ShadowingPractice = 5,
	// Hajime - 初め
	// 3 shadowing practices / total
	// Manabu - 学ぶ
	// 5 shadowing practices / day
	// Jōtatsu - 上達
	// 10 shadowing practices / day
}